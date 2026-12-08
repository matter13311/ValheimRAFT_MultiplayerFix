using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ValheimVehicles.BepInExConfig;
using ValheimVehicles.ModSupport;
using ValheimVehicles.RPC;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.PowerSystem;
using ValheimVehicles.SharedScripts.PowerSystem.Compute;
using Zolantris.Shared;
using Zolantris.Shared.Debug;
namespace ValheimVehicles.Integrations;

public class PowerHoverComponent : MonoBehaviour, Hoverable, Interactable
{
  private PowerSourceBridge _powerSourceComponent;
  private PowerStorageBridge _powerStorageComponent;
  private bool HasPowerStorage = false;
  private bool HasPowerSource = false;
  public static int AddManyCount = 10;
  public static int AddOneCount = 1;

  public void Start()
  {
    _powerSourceComponent = GetComponent<PowerSourceBridge>();
    _powerStorageComponent = GetComponent<PowerStorageBridge>();

    HasPowerStorage = _powerStorageComponent != null;
    HasPowerSource = _powerSourceComponent != null;
  }

  public string EitrInventoryItem_TokenId = "$item_eitr";

  public List<Container> _NearByContainers = new();

  private static float _NearbyChestSearchRadius = 5f;
  private static float _NearbyChestSearchDebounce = 10f;
  private float _lastSearchTime;

  public void UpdateNearbyChests()
  {
    _NearByContainers.Clear();
    var colliders = Physics.OverlapSphere(transform.position, _NearbyChestSearchRadius, LayerMask.GetMask("piece"));
    foreach (var collider in colliders)
    {
      var container = collider.GetComponentInParent<Container>();
      if (container)
      {
        _NearByContainers.Add(container);
      }
    }

    var eitrNearby = 0;
    foreach (var nearByContainer in _NearByContainers)
    {
      eitrNearby += nearByContainer.GetInventory().CountItems(EitrInventoryItem_TokenId);
    }
    LoggerProvider.LogDebug($"Found {eitrNearby} items in {_NearByContainers.Count} containers");
  }

  /// <summary>
  /// Fork: fueling rewritten. Upstream sent the requested amount to the server, then removed the requested items
  /// from the player once the server answered, whatever the server actually took (it clamped to free space and
  /// lost the rest). Hold-E repeats and Shift presses stacked up overlapping requests that all counted the same
  /// inventory, and pressing with no eitr still played the interact animation. Now: one request per generator at
  /// a time, the server answers with the amount it accepted, and only that many items are removed.
  /// </summary>
  public static readonly Dictionary<string, int> PendingFuelPromisesResolutions = new();

  private const string PendingResolutionValue = "pending";
  private static readonly HashSet<string> PendingFuelCommitIds = new();

  private string? _activeCommitId;
  private float _lastHoldAddTime;
  private float _lastMessageTime;
  private const float HoldAddInterval = 0.3f;

  /// <summary>
  /// Called by the commit RPC with the amount of fuel the server accepted.
  /// </summary>
  public static void ResolveFuelCommit(string commitId, int acceptedAmount)
  {
    if (!PendingFuelCommitIds.Contains(commitId)) return;
    PendingFuelPromisesResolutions[commitId] = acceptedAmount;
  }

  private void ShowFuelMessage(string message, MessageHud.MessageType type = MessageHud.MessageType.Center)
  {
    if (Player.m_localPlayer == null) return;
    if (type == MessageHud.MessageType.Center && Time.time < _lastMessageTime + 1f) return;
    _lastMessageTime = Time.time;
    Player.m_localPlayer.Message(type, message);
  }

  private int CountFuelInContainers()
  {
    if (!PowerSystemConfig.PowerSource_AllowNearbyFuelingWithEitr.Value) return 0;
    var total = 0;
    foreach (var container in _NearByContainers)
    {
      if (!container) continue;
      var inventory = container.GetInventory();
      if (inventory == null) continue;
      total += inventory.CountItems(EitrInventoryItem_TokenId);
    }
    return total;
  }

  private int RemoveFuelItems(Player player, int amount)
  {
    var removed = 0;
    var playerInventory = player ? player.GetInventory() : null;
    if (playerInventory != null)
    {
      removed += ValheimContainerTracker.RemoveItemsByName(playerInventory, EitrInventoryItem_TokenId, amount);
    }

    if (removed < amount && PowerSystemConfig.PowerSource_AllowNearbyFuelingWithEitr.Value)
    {
      foreach (var container in _NearByContainers)
      {
        if (removed >= amount) break;
        if (!container) continue;
        var inventory = container.GetInventory();
        if (inventory == null) continue;
        removed += ValheimContainerTracker.RemoveItemsByName(inventory, EitrInventoryItem_TokenId, amount - removed);
      }
    }

    return removed;
  }

  public IEnumerator WaitForFuelToCommit(Player player, string commitId, PowerSourceData sourceData)
  {
    var timer = DebugSafeTimer.StartNew();
    var acceptedAmount = -1;
    while (timer.ElapsedMilliseconds < 10000f)
    {
      if (PendingFuelPromisesResolutions.TryGetValue(commitId, out var resolved) && resolved >= 0)
      {
        acceptedAmount = resolved;
        break;
      }
      yield return null;
    }

    PendingFuelPromisesResolutions.Remove(commitId);
    PendingFuelCommitIds.Remove(commitId);
    if (_activeCommitId == commitId) _activeCommitId = null;

    if (acceptedAmount < 0)
    {
      ShowFuelMessage(ModTranslations.PowerSource_Message_FailedToAdd, MessageHud.MessageType.TopLeft);
      yield break;
    }

    sourceData?.Load();

    if (acceptedAmount == 0)
    {
      ShowFuelMessage("Generator is full");
      yield break;
    }

    var removed = player ? RemoveFuelItems(player, acceptedAmount) : 0;
    if (removed < acceptedAmount)
    {
      LoggerProvider.LogWarning($"[PowerHoverComponent] Server accepted {acceptedAmount} eitr but only {removed} could be removed from inventory.");
    }

    var fuelText = sourceData != null ? $" (fuel {MathUtils.RoundToHundredth(sourceData.Fuel)}/{sourceData.FuelCapacity})" : "";
    ShowFuelMessage($"Added {acceptedAmount} Eitr{fuelText}", MessageHud.MessageType.TopLeft);
  }

  /// <summary>
  /// Sends one fuel request to the server. Returns false (no interact animation) if nothing can be added.
  /// </summary>
  public bool TryAddFuel(Humanoid user, int amountToAdd)
  {
    if (!user.IsPlayer()) return false;
    var player = user.GetComponent<Player>();
    if (!player || _powerSourceComponent == null) return false;

    // still waiting on the server for the previous request: ignore quietly.
    if (_activeCommitId != null) return false;

    if (PowerSystemConfig.PowerSource_AllowNearbyFuelingWithEitr.Value && Time.time > _lastSearchTime + _NearbyChestSearchDebounce)
    {
      _lastSearchTime = Time.time;
      UpdateNearbyChests();
    }

    var playerInventory = player.GetInventory();
    var available = playerInventory != null ? playerInventory.CountItems(EitrInventoryItem_TokenId) : 0;
    available += CountFuelInContainers();
    if (available <= 0)
    {
      ShowFuelMessage("You have no Eitr");
      return false;
    }

    var data = _powerSourceComponent.Data;
    var freeSpace = Mathf.FloorToInt(data.FuelCapacity - data.Fuel - data.PendingFuel);
    if (freeSpace <= 0)
    {
      ShowFuelMessage("Generator is full");
      return false;
    }

    var amount = Mathf.Min(amountToAdd, available, freeSpace);
    if (amount <= 0) return false;

    var netView = GetComponent<ZNetView>();
    if (!netView || netView.GetZDO() == null) return false;

    var commitId = Guid.NewGuid().ToString();
    _activeCommitId = commitId;
    PendingFuelCommitIds.Add(commitId);
    PendingFuelPromisesResolutions[commitId] = -1;
    StartCoroutine(WaitForFuelToCommit(player, commitId, data));
    PowerSystemRPC.Request_AddFuelToSource(netView.GetZDO().m_uid, amount, commitId);
    return true;
  }

  public bool PowerSourceInteract(Humanoid user, bool hold, bool alt)
  {
    if (!HasPowerSource) return false;

    // Holding E keeps adding one at a time (throttled). Shift+E adds up to 10 per press, not on hold repeats.
    if (hold)
    {
      if (alt) return false;
      if (Time.time < _lastHoldAddTime + HoldAddInterval) return false;
      _lastHoldAddTime = Time.time;
      return TryAddFuel(user, AddOneCount);
    }

    _lastHoldAddTime = Time.time;
    return TryAddFuel(user, alt ? AddManyCount : AddOneCount);
  }

  public bool Interact(Humanoid user, bool hold, bool alt)
  {
    return PowerSourceInteract(user, hold, alt);
  }

  public bool UseItem(Humanoid user, ItemDrop.ItemData item)
  {
    return false;
  }

  public void GetHoldText()
  {

  }

  /// <summary>
  /// Todo consider moving this to a static helper elsewhere.
  /// </summary>
  /// <param name="PowerConduit"></param>
  /// <returns></returns>
  public static string GetPowerConduitHoverText(PowerConduitData PowerConduit)
  {
    var baseString = PowerConduit.Mode == PowerConduitMode.Charge ? ModTranslations.PowerConduit_ChargePlate_Name : ModTranslations.PowerConduit_DrainPlate_Name;

    var stateText = PowerNetworkController.GetDrainMechanismActivationStatus(PowerConduit.IsActive, PowerConduit.HasPlayersWithEitr);
    baseString += "\n";
    baseString += $"[{stateText}]";

    return baseString;
  }


  public string GetHoverText()
  {
    var outString = "";
    if (HasPowerSource)
    {
      outString += $"{ModTranslations.PowerSource_Interact_AddOne}\n{ModTranslations.PowerSource_Interact_AddMany}\n";
      outString += $"{ModTranslations.Power_NetworkInfo_NetworkFuel}: {MathUtils.RoundToHundredth(_powerSourceComponent.Data.Fuel)}/{_powerSourceComponent.Data.FuelCapacity}";
    }
    if (HasPowerStorage)
    {
      if (outString != "")
      {
        outString += "\n";
      }
      outString += $"{ModTranslations.Power_NetworkInfo_NetworkPowerCapacity}: {MathUtils.RoundToHundredth(_powerStorageComponent.Data.Energy)}/{_powerStorageComponent.Data.EnergyCapacity}";
    }

    // Only need networkId from either of these.
    if (HasPowerStorage)
    {
      outString += "\n";
      outString += PowerNetworkController.GetNetworkPowerStatusString(_powerStorageComponent.NetworkId);
    }
    else if (HasPowerSource)
    {
      outString += "\nNetwork Data";
      outString += PowerNetworkController.GetNetworkPowerStatusString(_powerSourceComponent.NetworkId);
    }

    return outString;
  }

  /// <summary>
  /// Ignore this only for item hovering which cannot be done...yet.
  /// </summary>
  /// <returns></returns>
  public string GetHoverName()
  {
    return "Power Source";
  }

  public float GetHoverOffset()
  {
    return 0f;
  }
}