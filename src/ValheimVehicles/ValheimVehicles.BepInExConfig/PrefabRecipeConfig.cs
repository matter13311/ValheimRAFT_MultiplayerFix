using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Jotunn.Configs;
using UnityEngine;
using ValheimVehicles.SharedScripts;
using ValheimVehicles.SharedScripts.Enums;
using ValheimVehicles.SharedScripts.Modules;
using Zolantris.Shared;

namespace ValheimVehicles.BepInExConfig;

public class PrefabRecipeConfig : BepInExBaseConfig<PrefabRecipeConfig>
{
  private const string BaseSectionName = "RecipeConfig";
  private const string SectionNameHullMaterial = "RecipeConfig: HullMaterial";
  public static ConfigEntry<float> HullMaterialIronRatio = null!;
  public static ConfigEntry<float> HullMaterialBronzeRatio = null!;
  public static ConfigEntry<float> HullMaterialWoodRatio = null!;
  public static ConfigEntry<float> HullMaterialYggdrasilWoodRatio = null!;
  public static ConfigEntry<float> HullMaterialNailsRatio = null!;

  private const string OldTurretRecipe = "Bronze,4,true|Chain,1,true|Iron,2,true";

  public static readonly Dictionary<string, RequirementConfig[]> DefaultRequirements = new()
  {
    {
      PrefabNames.CannonballExplosive, new[]
      {
        new RequirementConfig { Item = "BlackMetal", Amount = 1, Recover = true },
        new RequirementConfig { Item = "Coal", Amount = 1, Recover = true }
      }
    },
    {
      PrefabNames.CannonballSolid, new[]
      {
        new RequirementConfig { Item = "Bronze", Amount = 1, Recover = true }
      }
    },
    {
      PrefabNames.CannonFixedTier1, [
        new RequirementConfig
        {
          Amount = 4,
          Item = "Bronze",
          Recover = true
        },
        new RequirementConfig
        {
          Amount = 6,
          Item = "Wood",
          Recover = true
        }
      ]
    },
    {
      // Double Auto Cannon (two barrels). Upstream default was Bronze 4, Chain 1, Iron 2 (see OldTurretRecipe).
      PrefabNames.CannonTurretTier1, [
        new RequirementConfig { Amount = 16, Item = "Bronze", Recover = true },
        new RequirementConfig { Amount = 4, Item = "Chain", Recover = true },
        new RequirementConfig { Amount = 10, Item = "Iron", Recover = true },
        // Mistlands part (vanilla ballista uses it too), so turrets are late game.
        new RequirementConfig { Amount = 4, Item = "MechanicalSpring", Recover = true }
      ]
    },
    {
      // Auto Cannon (one barrel).
      PrefabNames.CannonTurretSingle, [
        new RequirementConfig { Amount = 8, Item = "Bronze", Recover = true },
        new RequirementConfig { Amount = 2, Item = "Chain", Recover = true },
        new RequirementConfig { Amount = 4, Item = "Iron", Recover = true },
        new RequirementConfig { Amount = 2, Item = "MechanicalSpring", Recover = true }
      ]
    },
    {
      // Crewed Ballista (fork). Vanilla ballista parts, but no Black Metal so it can be tested before Mistlands.
      PrefabNames.CrewedBallista, [
        new RequirementConfig { Amount = 10, Item = "FineWood", Recover = true },
        new RequirementConfig { Amount = 4, Item = "Bronze", Recover = true },
        new RequirementConfig { Amount = 4, Item = "Iron", Recover = true },
        new RequirementConfig { Amount = 2, Item = "Chain", Recover = true }
      ]
    },
    {
      // Crewed Cannon (fork): a bit more than the fixed cannon (Bronze 4, Wood 6) for the turning carriage.
      PrefabNames.CrewedCannon, [
        new RequirementConfig { Amount = 6, Item = "Bronze", Recover = true },
        new RequirementConfig { Amount = 8, Item = "Wood", Recover = true },
        new RequirementConfig { Amount = 1, Item = "Chain", Recover = true }
      ]
    },
    {
      // Crewed Twin Cannon (fork): 2 barrels, mid game (iron).
      PrefabNames.CrewedCannonTwin, [
        new RequirementConfig { Amount = 12, Item = "Bronze", Recover = true },
        new RequirementConfig { Amount = 8, Item = "Iron", Recover = true },
        new RequirementConfig { Amount = 10, Item = "FineWood", Recover = true },
        new RequirementConfig { Amount = 2, Item = "Chain", Recover = true }
      ]
    },
    {
      // Crewed Quad Cannon (fork): 4 barrels, late game (black metal).
      PrefabNames.CrewedCannonQuad, [
        new RequirementConfig { Amount = 15, Item = "BlackMetal", Recover = true },
        new RequirementConfig { Amount = 15, Item = "Iron", Recover = true },
        new RequirementConfig { Amount = 10, Item = "YggdrasilWood", Recover = true },
        new RequirementConfig { Amount = 4, Item = "Chain", Recover = true }
      ]
    },
    {
      // Repeater Ballista (fork): rapid fire, so late game (Mistlands) and expensive.
      PrefabNames.RepeaterBallista, [
        new RequirementConfig { Amount = 10, Item = "BlackMetal", Recover = true },
        new RequirementConfig { Amount = 10, Item = "YggdrasilWood", Recover = true },
        new RequirementConfig { Amount = 4, Item = "MechanicalSpring", Recover = true },
        new RequirementConfig { Amount = 6, Item = "Iron", Recover = true }
      ]
    },
    {
      // Repeater Bolts: 50 per craft at the forge (ItemConfig.Amount).
      PrefabNames.RepeaterBolt, [
        new RequirementConfig { Amount = 2, Item = "Wood", Recover = false },
        new RequirementConfig { Amount = 1, Item = "Iron", Recover = false }
      ]
    },
    {
      PrefabNames.CannonControlCenter, [
        new RequirementConfig
        {
          Amount = 2,
          Item = "Bronze",
          Recover = true
        }
      ]
    },
    {
      PrefabNames.CannonHandHeldItem, [
        new RequirementConfig
        {
          Amount = 4,
          Item = "Bronze",
          Recover = true,
          AmountPerLevel = 1
        },
        new RequirementConfig
        {
          Amount = 1,
          Item = "Chain",
          Recover = true
        }
      ]
    },
    {
      PrefabNames.PowderBarrel, [
        new RequirementConfig { Item = "Wood", Amount = 4, Recover = true },
        new RequirementConfig { Item = "Coal", Amount = 20, Recover = true }
      ]
    },
    // hull materials
    {
      GetHullMaterialRecipe(HullMaterial.Iron), [
        new RequirementConfig
        {
          Amount = 1,
          Item = "Iron",
          Recover = true
        },
        new RequirementConfig
        {
          Amount = 1,
          Item = "Bronze",
          Recover = true
        },
        new RequirementConfig
        {
          Amount = 2, Item = "BronzeNails", Recover = true
        },
        new RequirementConfig
          { Amount = 1, Item = "YggdrasilWood", Recover = true }
      ]
    },
    {
      GetHullMaterialRecipe(HullMaterial.Wood), [
        new RequirementConfig
          { Amount = 2, Item = "Wood", Recover = true }
      ]
    }
    // end <hull-materials>
  };

  public static string GetHullMaterialRecipe(string hullMaterialVariant)
  {
    return $"hull_base_recipe_{hullMaterialVariant}";
  }

  public static int GetHullMaterialAmountByItem(string ItemId, int materialCount)
  {
    return ItemId switch
    {
      "Iron" => Mathf.RoundToInt(Mathf.Clamp(materialCount * HullMaterialIronRatio.Value, 0, 100)),
      "Bronze" => Mathf.RoundToInt(Mathf.Clamp(materialCount * HullMaterialBronzeRatio.Value, 0, 100)),
      "YggdrasilWood" => Mathf.RoundToInt(Mathf.Clamp(materialCount * HullMaterialYggdrasilWoodRatio.Value, 0, 100)),
      "BronzeNails" => Mathf.RoundToInt(Mathf.Clamp(materialCount * HullMaterialNailsRatio.Value, 0, 100)),
      "Wood" => Mathf.RoundToInt(Mathf.Clamp(materialCount * HullMaterialWoodRatio.Value, 0, 100)),
      _ => 1
    };
  }

  public static RequirementConfig[] GetHullMaterialRecipeConfig(string hullMaterialVariant, int materialCount)
  {
    var materialRecipeName = GetHullMaterialRecipe(hullMaterialVariant);
    var baseRequirements = GetRequirements(materialRecipeName);
    if (baseRequirements.Length == 0)
    {
      LoggerProvider.LogError($"No base requirements set for hull material {materialRecipeName} of variant <{hullMaterialVariant}>");
      return baseRequirements;
    }

    return baseRequirements.Select(r => new RequirementConfig
    {
      Item = r.Item,
      Amount = GetHullMaterialAmountByItem(r.Item, materialCount),
      Recover = r.Recover,
      AmountPerLevel = r.AmountPerLevel
    }).ToArray();
  }

  // Map: prefabName => config entry
  public static Dictionary<string, ConfigEntry<string>> RecipeRequirementConfigs { get; } = new();
  private const string ratioDescription = "For configuring hull size ratio. EG materialValue 2x2=4 but ratio 1/4 would get 1 of <itemName>. (rounds to lowets 0 or nearest int). This is meant for the default recipe. Customize the base recipe if you want to override things.";
  private const string ratioDescriptionShort = "For configuring hull size ratio";

  public void AddHullRecipeModifierConfig(ConfigFile config)
  {

    HullMaterialIronRatio = config.Bind(
      SectionNameHullMaterial,
      "IronRatio",
      0.25f,
      ratioDescription
    );
    HullMaterialBronzeRatio = config.Bind(
      SectionNameHullMaterial,
      "BronzeRatio",
      0.25f,
      ratioDescriptionShort
    );
    HullMaterialWoodRatio = config.Bind(
      SectionNameHullMaterial,
      "WoodRatio",
      2f,
      ratioDescriptionShort
    );
    HullMaterialYggdrasilWoodRatio = config.Bind(
      SectionNameHullMaterial,
      "YggdrasilWoodRatio",
      1f,
      ratioDescriptionShort
    );

    HullMaterialNailsRatio = config.Bind(
      SectionNameHullMaterial,
      "NailsRatio",
      1f,
      ratioDescriptionShort
    );
  }

  public override void OnBindConfig(ConfigFile config)
  {
    AddHullRecipeModifierConfig(config);

    var isFirst = true;
    foreach (var kvp in DefaultRequirements)
    {
      var prefabName = kvp.Key;
      var defaultArray = kvp.Value;
      var defaultString = ToConfigString(defaultArray);

      var description = isFirst
        ? $"Recipe requirements for {prefabName}.\n" +
          "Format: ItemName,Amount[,Recover][,AmountPerLevel]|... (e.g., BlackPowder,2,true|Bronze,1,true)\n" +
          "Recover is optional (defaults true). AmountPerLevel is optional (defaults 0). Amount is clamped between 0 and 100. No decimals are allowed."
        : $"Recipe requirements for {prefabName}.";

      RecipeRequirementConfigs[prefabName] = config.Bind(
        BaseSectionName,
        prefabName,
        defaultString,
        description
      );
      // Existing configs keep the old cheap turret price; move them to the new default unless it was customized.
      if (prefabName == PrefabNames.CannonTurretTier1 &&
          RecipeRequirementConfigs[prefabName].Value.Replace(" ", "") == OldTurretRecipe)
      {
        RecipeRequirementConfigs[prefabName].Value = defaultString;
      }
      isFirst = false;
    }
  }

  public static RequirementConfig[] GetRequirements(string prefabName)
  {
    if (RecipeRequirementConfigs.TryGetValue(prefabName, out var entry))
    {
      var val = entry.Value?.Trim();
      if (!string.IsNullOrEmpty(val))
      {
        var parsed = ParseRequirements(val);
        if (parsed.Length > 0)
          return parsed;
      }
    }
    // Fallback to in-memory default array
    return DefaultRequirements.TryGetValue(prefabName, out var def) ? def : [];
  }

  // Parser supporting: Item,Amount[,Recover][,AmountPerLevel]
  public static RequirementConfig?[] ParseRequirements(string configValue)
  {
    if (string.IsNullOrEmpty(configValue))
      return [];

    return configValue.Split('|')
      .Where(req =>
      {
        var parts = req.Split(',');
        if (parts.Length < 2)
        {
          LoggerProvider.LogWarning($"Invalid requirement entry: \"{req}\". Format should be Item,Amount[,Recover][,AmountPerLevel]");
          return false;
        }
        return true;
      })
      .Select(req =>
      {
        var parts = req.Split(',');
        return new RequirementConfig
        {
          Item = parts[0].Trim(),
          Amount = MathX.Clamp(int.TryParse(parts[1], out var amt) ? amt : 1, 0, 100),
          Recover = parts.Length <= 2 || !bool.TryParse(parts[2], out var recover) || recover,
          AmountPerLevel = parts.Length > 3 && int.TryParse(parts[3], out var perLvl) ? perLvl : 0
        };
      })
      .ToArray();
  }

  // Serializes RequirementConfig[] to a config string
  private static string ToConfigString(RequirementConfig[] reqs)
  {
    return string.Join("|", reqs.Select(r =>
      $"{r.Item},{r.Amount},{r.Recover.ToString().ToLower()}{(r.AmountPerLevel > 0 ? $",{r.AmountPerLevel}" : "")}"));
  }
}