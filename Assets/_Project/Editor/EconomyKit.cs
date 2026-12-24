using System.Collections.Generic;
using Rossi.Data;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Creates goods, trades and the economy asset, and gives every address its business. An asset that exists is never changed.
    /// The addresses are set up once, while the game config has no economy yet, so later changes in the Inspector stay.
    /// </summary>
    internal static class EconomyKit
    {
        private const string Data = CityKit.Root + "Data/", Book = Data + "Economy.asset", Charter = Data + "Little Italy.asset";

        private static readonly Dictionary<string, GoodSO> goods = new();
        private static readonly Dictionary<string, TradeSO> trades = new();

        [MenuItem("Rossi/Kit/Build goods economy")]
        private static void Build()
        {
            var charter = AssetDatabase.LoadAssetAtPath<GameConfigSO>(Charter);
            if (!charter) { Debug.LogError("The game config is missing: " + Charter); return; }
            goods.Clear();
            trades.Clear();
            foreach (string folder in new[] { "Goods", "Trades" }) if (!AssetDatabase.IsValidFolder(Data + folder)) AssetDatabase.CreateFolder(Data.TrimEnd('/'), folder);
            Goods();
            Trades();
            var book = Economy();
            if (!charter.economy)
            {
                if (!Addresses()) return;
                charter.economy = book;
                EditorUtility.SetDirty(charter);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Goods economy: {goods.Count} goods and {trades.Count} trades.");
        }

        // The order is the order in the interface.
        private static EconomySO Economy()
        {
            var book = AssetDatabase.LoadAssetAtPath<EconomySO>(Book);
            if (book) return book;
            book = ScriptableObject.CreateInstance<EconomySO>();
            book.goods = new[] { goods["Grain"], goods["Provisions"], goods["Moonshine"], goods["Tobacco"], goods["Cloth"], goods["Coal"] };
            AssetDatabase.CreateAsset(book, Book);
            return book;
        }

        private static void Goods()
        {
            Good("Grain", "sack", 5, "grain", new Color(.84f, .69f, .36f));
            Good("Provisions", "crate", 10, "bread", new Color(.56f, .66f, .36f));
            Good("Moonshine", "barrel", 28, "barrel", new Color(.78f, .45f, .20f), true);
            Good("Tobacco", "case", 12, "leaf", new Color(.55f, .38f, .24f));
            Good("Cloth", "bale", 9, "cloth", new Color(.45f, .55f, .68f));
            Good("Coal", "sack", 4, "coal", new Color(.42f, .42f, .44f));
        }

        private static void Good(string name, string unit, int price, string icon, Color tint, bool illegal = false)
        {
            string path = Data + "Goods/" + name + ".asset";
            var good = AssetDatabase.LoadAssetAtPath<GoodSO>(path);
            if (!good)
            {
                good = ScriptableObject.CreateInstance<GoodSO>();
                (good.goodName, good.unit, good.price, good.icon, good.tint, good.illegal) = (name, unit, price, icon, tint, illegal);
                AssetDatabase.CreateAsset(good, path);
            }
            goods[name] = good;
        }

        // Name, needs, makes, store room, seconds, income, heat, wash, illegal.
        private static void Trades()
        {
            Trade("Freight depot", "", "Grain 4, Provisions 5, Tobacco 1, Cloth 1", 60, 8, 0);
            Trade("Distillery", "Grain 1, Coal 1", "Moonshine 3", 18, 8, 0, 5, 0, true);
            Trade("Speakeasy", "Moonshine 1", "", 18, 8, 145, 10, 0, true);
            Trade("Grocery", "Provisions 1", "", 18, 8, 88, 0, 60);
            Trade("Restaurant", "Provisions 1", "", 18, 8, 103, 0, 74);
            Trade("Saloon", "Moonshine 1", "", 8, 20, 40, 3, 0, true);
            Trade("Casino", "Moonshine 1, Tobacco 1", "", 8, 20, 220, 6, 0, true);
            Trade("Pool hall", "Tobacco 1", "", 8, 30, 30);
            Trade("Corner grocery", "Provisions 1", "", 8, 30, 26, 0, 12);
            Trade("Bakery", "Grain 1", "Provisions 2", 12, 30, 18);
            Trade("Butcher", "Provisions 1", "", 8, 35, 32);
            Trade("Cafe", "Provisions 1", "", 8, 35, 20);
            Trade("Dairy", "Grain 1", "Provisions 2", 12, 30, 14);
            Trade("Drugstore", "Moonshine 1", "", 6, 60, 45);
            Trade("Hardware", "Coal 1", "", 6, 45, 22);
            Trade("Tailor", "Cloth 1", "", 6, 40, 30);
            Trade("Hat shop", "Cloth 1", "", 6, 40, 24);
            Trade("Shoe repair", "Cloth 1", "", 6, 60, 12);
            Trade("Button factory", "Coal 1", "Cloth 2", 12, 40, 10);
            Trade("Laundry", "Coal 1", "", 8, 35, 16);
            Trade("Coal yard", "", "Coal 3", 30, 12, 0);
            Trade("Printing", "Coal 1", "", 6, 45, 26);
            Trade("Cinema", "Provisions 1", "", 8, 40, 48);
            Trade("Garage", "Coal 1", "", 6, 50, 30);
            Trade("Warehouse", "", "Tobacco 2, Cloth 2", 24, 20, 0);
            Trade("Barber", "Tobacco 1", "", 6, 45, 14);
            Trade("Tobacconist", "Tobacco 1", "", 8, 40, 20);
            Trade("Undertaker", "Cloth 1", "", 6, 60, 40);
            Trade("Pawnshop", "", "", 1, 40, 24);
        }

        private static void Trade(string name, string needs, string makes, int capacity, float seconds, int income, int heat = 0, int wash = 0, bool illegal = false)
        {
            string path = Data + "Trades/" + name + ".asset";
            var trade = AssetDatabase.LoadAssetAtPath<TradeSO>(path);
            if (!trade)
            {
                trade = ScriptableObject.CreateInstance<TradeSO>();
                (trade.tradeName, trade.needs, trade.makes, trade.capacity, trade.seconds, trade.income) = (name, Amounts(needs), Amounts(makes), capacity, seconds, income);
                (trade.heat, trade.wash, trade.illegal) = (heat, wash, illegal);
                AssetDatabase.CreateAsset(trade, path);
            }
            trades[name] = trade;
        }

        // "Grain 1, Coal 1"
        private static TradeSO.Amount[] Amounts(string list)
        {
            if (list.Length == 0) return System.Array.Empty<TradeSO.Amount>();
            return System.Array.ConvertAll(list.Split(','), part =>
            {
                var words = part.Trim().Split(' ');
                return new TradeSO.Amount { good = goods[words[0]], units = int.Parse(words[1]) };
            });
        }

        // ---------------------------------------------------------------- the street
        private static bool Addresses()
        {
            bool whole = Site("Distillery", "Distillery") & Site("Grocery", "Grocery") & Site("Speakeasy", "Speakeasy") & Site("Trattoria", "Restaurant") & Site("Freight depot", "Freight depot");
            whole &= Shop("Tailor", "Tailor") & Shop("Barber", "Barber") & Shop("Bakery", "Bakery") & Shop("Cigars", "Tobacconist") & Shop("Butcher", "Butcher") & Shop("Pharmacy", "Drugstore") & Shop("Hardware", "Hardware") & Shop("Cafe", "Cafe");
            // File, business, flats, old name and job of the keeper, new name and job.
            whole &= House("Baxter 60", "Saloon", 4, "Fusco Rooming House", "landlord", "Fusco Saloon", "saloon keeper");
            whole &= House("Baxter 64", "Laundry", 2);
            whole &= House("Baxter 68", null, 10);
            whole &= House("Baxter 72", "Printing", 0, "Scala Printing Shop", "printer", "Scala Printing", "printer");
            whole &= House("Baxter 76", "Corner grocery", 6, "Corner House", "landlady", "Longo Grocery", "grocer");
            whole &= House("Baxter 86", null, 10);
            whole &= House("Baxter 90", "Pool hall", 0);
            whole &= House("Baxter 94", null, 6);
            whole &= House("Baxter 98", "Pawnshop", 4);
            whole &= House("Baxter 102", "Coal yard", 0, "Sanna Coal Cellar", "coal dealer", "Sanna Coal Yard", "coal dealer");
            whole &= House("Mott 59", "Saloon", 6, "Mott Rooming House", "landlord", "Doyle Saloon", "saloon keeper");
            whole &= House("Mott 63", "Undertaker", 2);
            whole &= House("Mott 67", null, 10);
            whole &= House("Mott 71", "Button factory", 0);
            whole &= House("Mott 75", "Drugstore", 6, "Mott Corner House", "landlord", "Mazza Drugs", "druggist");
            whole &= House("Mott 85", "Shoe repair", 0);
            whole &= House("Mott 89", null, 3);
            whole &= House("Mott 93", "Casino", 0, "Sons of Naples Club", "club steward", "Sons of Naples", "casino manager");
            whole &= House("Mott 97", "Cinema", 0, "Villa Music School", "music teacher", "Villa Theatre", "theatre owner");
            whole &= House("Mott 101", null, 8);
            whole &= House("Hester 70", "Garage", 0, "Gatti Stables", "stableman", "Gatti Garage", "garage owner");
            whole &= House("Hester 92", "Hat shop", 0);
            whole &= House("Broome 69", "Dairy", 0);
            whole &= House("Broome 91", "Warehouse", 0, "Santoro Chandlery", "candle maker", "Santoro Warehouse", "warehouse owner");
            return whole;
        }

        private static bool Site(string file, string trade)
        {
            var site = Load<BuildingArchetypeSO>(Data + file + ".asset");
            if (!site) return false;
            if (!site.trade) site.trade = trades[trade];
            EditorUtility.SetDirty(site);
            return true;
        }

        private static bool Shop(string file, string trade)
        {
            var shop = Load<ShopSO>(Data + "Shops/" + file + ".asset");
            if (!shop) return false;
            if (!shop.business) shop.business = trades[trade];
            EditorUtility.SetDirty(shop);
            return true;
        }

        // A name or a job that somebody changed by hand stays.
        private static bool House(string file, string trade, int flats, string oldName = null, string oldJob = null, string name = null, string job = null)
        {
            var house = Load<ShopSO>(Data + "Shops/Houses/" + file + ".asset");
            if (!house) return false;
            if (trade != null && !house.business) house.business = trades[trade];
            house.flats = flats;
            if (name != null && house.shopName == oldName) house.shopName = name;
            if (job != null && house.trade == oldJob) house.trade = job;
            EditorUtility.SetDirty(house);
            return true;
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) Debug.LogError("Missing asset, the economy is not switched on: " + path);
            return asset;
        }
    }
}
