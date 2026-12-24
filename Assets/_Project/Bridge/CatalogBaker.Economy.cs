using System;
using System.Collections.Generic;
using MafiaSim.Core;
using Rossi.Data;
using UnityEngine;

namespace Rossi.Bridge
{
    public static partial class CatalogBaker
    {
        // Goods, trades and which address runs which trade, in mark order.
        private static EconomyRules Goods(GameConfigSO config, Front[] fronts, ShopFront[] shops)
        {
            var book = config.economy;
            int Ticks(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds * config.frequency));
            var goods = book.goods ?? Array.Empty<GoodSO>();
            var used = new List<TradeSO>();
            var tradeOf = new int[fronts.Length + shops.Length];
            for (int i = 0; i < fronts.Length; i++) tradeOf[i] = Number(used, fronts[i].recipe.trade);
            for (int i = 0; i < shops.Length; i++) tradeOf[fronts.Length + i] = Number(used, shops[i].shop.business);
            return new EconomyRules
            {
                // An empty slot in the list keeps its number, so the interface finds the same goods under the same index.
                Goods = Array.ConvertAll(goods, g => g ? new GoodDef(g.goodName, g.unit, g.price, g.illegal) : new GoodDef("Nothing", "crate", 0, false)),
                Trades = used.ConvertAll(t => new TradeDef(t.tradeName, Amounts(t, t.needs, goods), Amounts(t, t.makes, goods), Ticks(t.seconds), t.capacity, t.income, t.heat, t.wash, t.illegal)).ToArray(),
                TradeOf = tradeOf, LocalPercent = book.localPercent, ProtectorPercent = book.protectorPercent, FencePercent = book.fencePercent,
                CartUnits = book.cartUnits, CartTicks = Ticks(book.cartSeconds), WholesaleTicks = Ticks(book.wholesaleSeconds)
            };
        }

        private static int Number(List<TradeSO> used, TradeSO trade)
        {
            if (!trade) return -1;
            int number = used.IndexOf(trade);
            if (number >= 0) return number;
            used.Add(trade);
            return used.Count - 1;
        }

        // Goods that are missing in the economy asset cannot be carried or sold. Say so instead of stopping the game.
        private static GoodAmount[] Amounts(TradeSO trade, TradeSO.Amount[] list, GoodSO[] goods)
        {
            var amounts = new List<GoodAmount>();
            foreach (var amount in list ?? Array.Empty<TradeSO.Amount>())
            {
                int good = amount.good ? Array.IndexOf(goods, amount.good) : -1;
                if (good >= 0) amounts.Add(new GoodAmount(good, Mathf.Max(1, amount.units)));
                else Debug.LogWarning(trade.name + " uses goods that are not listed in the economy asset.", trade);
            }
            return amounts.ToArray();
        }
    }
}
