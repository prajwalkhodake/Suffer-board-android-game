using System.IO;
using Skyrift.Data;
using UnityEditor;
using UnityEngine;

namespace Skyrift.Editor
{
    /// <summary>
    /// M3 asset creation helper: creates the 3 characters (Courier, Rogue, Tank),
    /// their outfits, boards, and trails programmatically (TECH_DOC §7.1-7.2).
    ///
    /// Run this from the editor menu: Skyrift > Create M3 Assets
    /// </summary>
    public static class M3AssetCreationHelper
    {
        private const string CharacterDir = "Assets/_Project/Data/Characters";
        private const string OutfitDir = "Assets/_Project/Data/Outfits";
        private const string BoardDir = "Assets/_Project/Data/Boards";
        private const string TrailDir = "Assets/_Project/Data/Trails";
        private const string PerkDir = "Assets/_Project/Data/Perks";

        [MenuItem("Skyrift/M3 Setup/Create Character Assets")]
        public static void CreateCharacterAssets()
        {
            EnsureDirectories();

            // Create Courier character
            CreateCharacter(
                id: "char_courier",
                displayName: "Courier",
                description: "skyrift.character.courier.desc",
                portraitAddress: "address:// Courier portrait (placeholder)",
                prefabAddress: "address://Courier.prefab",
                perkId: "perk_courier",
                defaultOutfitId: "outfit_courier_default",
                unlockKind: UnlockKind.Free,
                price: null
            );

            // Create Rogue character
            CreateCharacter(
                id: "char_rogue",
                displayName: "Rogue",
                description: "skyrift.character.rogue.desc",
                portraitAddress: "address://Rogue portrait",
                prefabAddress: "address://Rogue.prefab",
                perkId: "perk_rogue",
                defaultOutfitId: "outfit_rogue_default",
                unlockKind: UnlockKind.SoftCurrency,
                price: new[] { new CurrencyAmount { currencyId = "coins", amount = 5000 } }
            );

            // Create Tank character
            CreateCharacter(
                id: "char_tank",
                displayName: "Tank",
                description: "skyrift.character.tank.desc",
                portraitAddress: "address://Tank portrait",
                prefabAddress: "address://Tank.prefab",
                perkId: "perk_tank",
                defaultOutfitId: "outfit_tank_default",
                unlockKind: UnlockKind.SoftCurrency,
                price: new[] { new CurrencyAmount { currencyId = "coins", amount = 7500 } }
            );

            Debug.Log("[M3] Created 3 characters (Courier, Rogue, Tank)");
        }

        [MenuItem("Skyrift/M3 Setup/Create Outfit Assets")]
        public static void CreateOutfitAssets()
        {
            EnsureDirectories();

            // Courier outfits
            CreateOutfit("outfit_courier_default", "Courier", "Default", "skyrift.outfit.courier.default", true, UnlockKind.Free, null, 0);
            CreateOutfit("outfit_courier_neon", "Courier", "Neon", "skyrift.outfit.courier.neon", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 2000 } }, 1);

            // Rogue outfits
            CreateOutfit("outfit_rogue_default", "Rogue", "Default", "skyrift.outfit.rogue.default", true, UnlockKind.Free, null, 0);
            CreateOutfit("outfit_rogue_shadow", "Rogue", "Shadow", "skyrift.outfit.rogue.shadow", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 2500 } }, 1);

            // Tank outfits
            CreateOutfit("outfit_tank_default", "Tank", "Default", "skyrift.outfit.tank.default", true, UnlockKind.Free, null, 0);
            CreateOutfit("outfit_tank_chrome", "Tank", "Chrome", "skyrift.outfit.tank.chrome", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 3000 } }, 1);
            CreateOutfit("outfit_tank_gold", "Tank", "Gold", "skyrift.outfit.tank.gold", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 5000 } }, 2);

            Debug.Log("[M3] Created 7 outfits (2-3 per character)");
        }

        [MenuItem("Skyrift/M3 Setup/Create Board Assets")]
        public static void CreateBoardAssets()
        {
            EnsureDirectories();

            CreateBoard("board_default", "Default Board", "skyrift.board.default", true, UnlockKind.Free, null, 0);
            CreateBoard("board_neon", "Neon Board", "skyrift.board.neon", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 1000 } }, 1);
            CreateBoard("board_carbon", "Carbon Board", "skyrift.board.carbon", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 2000 } }, 2);

            Debug.Log("[M3] Created 3 boards");
        }

        [MenuItem("Skyrift/M3 Setup/Create Trail Assets")]
        public static void CreateTrailAssets()
        {
            EnsureDirectories();

            CreateTrail("trail_default", "Default Trail", "skyrift.trail.default", true, UnlockKind.Free, null, 0);
            CreateTrail("trail_fire", "Fire Trail", "skyrift.trail.fire", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 1500 } }, 1);
            CreateTrail("trail_electric", "Electric Trail", "skyrift.trail.electric", false, UnlockKind.SoftCurrency, new[] { new CurrencyAmount { currencyId = "coins", amount = 2500 } }, 2);

            Debug.Log("[M3] Created 3 trails");
        }

        [MenuItem("Skyrift/M3 Setup/Create All M3 Assets")]
        public static void CreateAllM3Assets()
        {
            CreateCharacterAssets();
            CreateOutfitAssets();
            CreateBoardAssets();
            CreateTrailAssets();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[M3] All assets created successfully!");
        }

        // Helpers

        private static void EnsureDirectories()
        {
            foreach (var dir in new[] { CharacterDir, OutfitDir, BoardDir, TrailDir })
            {
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir);
                    string folderName = Path.GetFileName(dir);
                    if (AssetDatabase.IsValidFolder(parent))
                        AssetDatabase.CreateFolder(parent, folderName);
                }
            }
        }

        private static void CreateCharacter(
            string id, string displayName, string description,
            string portraitAddress, string prefabAddress,
            string perkId, string defaultOutfitId,
            UnlockKind unlockKind, CurrencyAmount[] price)
        {
            var char_def = ScriptableObject.CreateInstance<CharacterDefinition>();
            char_def.name = id;

            var so = new SerializedObject(char_def);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayNameKey").stringValue = $"skyrift.character.{displayName.ToLower()}.name";
            so.FindProperty("descriptionKey").stringValue = description;
            so.FindProperty("portraitAddress").stringValue = portraitAddress;
            so.FindProperty("prefabAddress").stringValue = prefabAddress;
            so.FindProperty("perkId").stringValue = perkId;
            so.FindProperty("defaultOutfitId").stringValue = defaultOutfitId;
            so.FindProperty("unlockKind").enumValueIndex = (int)unlockKind;

            if (price != null)
            {
                var priceArray = so.FindProperty("unlockPrice");
                priceArray.arraySize = price.Length;
                for (int i = 0; i < price.Length; i++)
                {
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("currencyId").stringValue = price[i].currencyId;
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("amount").longValue = price[i].amount;
                }
            }

            so.FindProperty("sortOrder").intValue = 0;
            so.ApplyModifiedProperties();

            string path = Path.Combine(CharacterDir, $"{id}.asset");
            AssetDatabase.CreateAsset(char_def, path);
        }

        private static void CreateOutfit(
            string id, string owner, string displayName, string description,
            bool isDefault, UnlockKind unlockKind, CurrencyAmount[] price, int sortOrder)
        {
            var outfit = ScriptableObject.CreateInstance<OutfitDefinition>();
            outfit.name = id;

            var so = new SerializedObject(outfit);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayNameKey").stringValue = $"skyrift.outfit.{owner.ToLower()}.{displayName.ToLower()}.name";
            so.FindProperty("descriptionKey").stringValue = description;
            so.FindProperty("prefabAddress").stringValue = $"address://{owner}{displayName}.prefab";
            so.FindProperty("materialVariantAddress").stringValue = $"address://{owner}{displayName}_material";
            so.FindProperty("ownerCharacterId").stringValue = $"char_{owner.ToLower()}";
            so.FindProperty("isDefault").boolValue = isDefault;
            so.FindProperty("unlockKind").enumValueIndex = (int)unlockKind;

            if (price != null)
            {
                var priceArray = so.FindProperty("unlockPrice");
                priceArray.arraySize = price.Length;
                for (int i = 0; i < price.Length; i++)
                {
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("currencyId").stringValue = price[i].currencyId;
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("amount").longValue = price[i].amount;
                }
            }

            so.FindProperty("sortOrder").intValue = sortOrder;
            so.ApplyModifiedProperties();

            string path = Path.Combine(OutfitDir, $"{id}.asset");
            AssetDatabase.CreateAsset(outfit, path);
        }

        private static void CreateBoard(
            string id, string displayName, string description,
            bool isDefault, UnlockKind unlockKind, CurrencyAmount[] price, int sortOrder)
        {
            var board = ScriptableObject.CreateInstance<BoardDefinition>();
            board.name = id;

            var so = new SerializedObject(board);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayNameKey").stringValue = $"skyrift.board.{displayName.ToLower().Replace(" ", "")}.name";
            so.FindProperty("descriptionKey").stringValue = description;
            so.FindProperty("prefabAddress").stringValue = $"address://{displayName.Replace(" ", "")}.prefab";
            so.FindProperty("materialVariantAddress").stringValue = $"address://{displayName.Replace(" ", "")}_material";
            so.FindProperty("isDefault").boolValue = isDefault;
            so.FindProperty("unlockKind").enumValueIndex = (int)unlockKind;

            if (price != null)
            {
                var priceArray = so.FindProperty("unlockPrice");
                priceArray.arraySize = price.Length;
                for (int i = 0; i < price.Length; i++)
                {
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("currencyId").stringValue = price[i].currencyId;
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("amount").longValue = price[i].amount;
                }
            }

            so.FindProperty("sortOrder").intValue = sortOrder;
            so.ApplyModifiedProperties();

            string path = Path.Combine(BoardDir, $"{id}.asset");
            AssetDatabase.CreateAsset(board, path);
        }

        private static void CreateTrail(
            string id, string displayName, string description,
            bool isDefault, UnlockKind unlockKind, CurrencyAmount[] price, int sortOrder)
        {
            var trail = ScriptableObject.CreateInstance<TrailDefinition>();
            trail.name = id;

            var so = new SerializedObject(trail);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("displayNameKey").stringValue = $"skyrift.trail.{displayName.ToLower().Replace(" ", "")}.name";
            so.FindProperty("descriptionKey").stringValue = description;
            so.FindProperty("prefabAddress").stringValue = $"address://{displayName.Replace(" ", "")}_trail.prefab";
            so.FindProperty("materialVariantAddress").stringValue = $"address://{displayName.Replace(" ", "")}_trail_material";
            so.FindProperty("isDefault").boolValue = isDefault;
            so.FindProperty("unlockKind").enumValueIndex = (int)unlockKind;

            if (price != null)
            {
                var priceArray = so.FindProperty("unlockPrice");
                priceArray.arraySize = price.Length;
                for (int i = 0; i < price.Length; i++)
                {
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("currencyId").stringValue = price[i].currencyId;
                    priceArray.GetArrayElementAtIndex(i).FindPropertyRelative("amount").longValue = price[i].amount;
                }
            }

            so.FindProperty("sortOrder").intValue = sortOrder;
            so.ApplyModifiedProperties();

            string path = Path.Combine(TrailDir, $"{id}.asset");
            AssetDatabase.CreateAsset(trail, path);
        }
    }
}
