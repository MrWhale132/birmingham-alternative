using System;
using System.Collections.Generic;

namespace BrassEngine.Core
{
    [Serializable]
    public class SlotConfig
    {
        public string SlotId;
        public List<string> AllowedIndustries = new List<string>();
    }

    [Serializable]
    public class MerchantTileConfig
    {
        public string TileId;
        // 0 to 3 industry IDs that can be sold to this tile; empty = blank tile (no beer)
        public List<string> AcceptedIndustries = new List<string>();
    }

    [Serializable]
    public class MapNodeConfig
    {
        public string NodeId;
        public string Name;
        public bool IsMerchant;
        public int MerchantLinkVp = 2;
        public MerchantRewardType MerchantRewardType = MerchantRewardType.None;
        public int MerchantRewardAmount;
        public List<string> MerchantAcceptedIndustries = new List<string>();
        public List<MerchantTileConfig> MerchantTiles = new List<MerchantTileConfig>(); // 0, 1, or 2 tiles
        public float X;
        public float Y;
        public List<SlotConfig> Slots = new List<SlotConfig>();
    }

    [Serializable]
    public class MapLinkConfig
    {
        public string LinkId;
        public string NodeA;
        public string NodeB;
        public LinkEraMask AllowedEras = LinkEraMask.Both;
    }

    [Serializable]
    public class IndustryLevelConfig
    {
        public string IndustryId;
        public string DisplayName;
        public int Level;
        public int Cost;
        public int CoalCost;
        public int IronCost;
        public ResourceType ProducesResource = ResourceType.None;
        public int ProducedAmount;
        public int IncomeSteps;
        public int VictoryPoints;
        public int LinkVictoryPoints;
        public bool CanSell;
        public int SellBeerCost;
        public bool AllowedInCanalEra = true;
        public bool AllowedInRailEra = true;
        public int TileCount = 1;
    }

    [Serializable]
    public class MarketConfig
    {
        // Price per unit indexed by remaining stock (0 = empty/max price, up to max stock)
        // E.g. if InitialCoalStock is 13 and CoalPrices has 14 entries, prices[stock] gives price to buy 1 unit.
        public List<int> CoalPrices = new List<int> { 8, 7, 7, 6, 6, 5, 5, 4, 4, 3, 3, 2, 2, 1, 1 };
        public int InitialCoalStock = 13;
        public int MaxCoalStock = 14;

        public List<int> IronPrices = new List<int> { 6, 5, 5, 4, 4, 3, 3, 2, 2, 1, 1 };
        public int InitialIronStock = 8;
        public int MaxIronStock = 10;

        public int GetCoalBuyPrice(int currentStock)
        {
            int idx = Math.Max(0, Math.Min(currentStock, CoalPrices.Count - 1));
            return CoalPrices[idx];
        }

        public int GetCoalSellPrice(int currentStockAfterAdd)
        {
            int idx = Math.Max(0, Math.Min(currentStockAfterAdd, CoalPrices.Count - 1));
            return CoalPrices[idx];
        }

        public int GetIronBuyPrice(int currentStock)
        {
            int idx = Math.Max(0, Math.Min(currentStock, IronPrices.Count - 1));
            return IronPrices[idx];
        }

        public int GetIronSellPrice(int currentStockAfterAdd)
        {
            int idx = Math.Max(0, Math.Min(currentStockAfterAdd, IronPrices.Count - 1));
            return IronPrices[idx];
        }
    }

    [Serializable]
    public class CardConfig
    {
        public CardKind Kind;
        public string TargetId;
        public int Count;
    }

    [Serializable]
    public class GameConfig
    {
        public string ConfigId = "custom_brass_v1";
        public string DisplayName = "Iron & Steam (Custom Brass Engine)";
        public int MinPlayers = 2;
        public int MaxPlayers = 4;
        public int StartingMoney = 17;
        public int StartingIncomeIndex = 10; // Index 10 = £0 income
        public int HandSize = 8;
        public int LoanAmount = 30;
        public int LoanIncomePenaltySteps = 3;
        public int CanalLinkCost = 3;
        public int RailSingleCost = 5;
        public int RailDoubleCost = 15;
        public bool RailDoubleRequiresBeer = true;
        public int MaxActionsPerTurn = 2;
        public int FirstRoundActionsPerTurn = 1;

        public List<MapNodeConfig> Nodes = new List<MapNodeConfig>();
        public List<MapLinkConfig> Links = new List<MapLinkConfig>();
        public List<IndustryLevelConfig> Industries = new List<IndustryLevelConfig>();
        public MarketConfig Market = new MarketConfig();
        public List<CardConfig> Deck = new List<CardConfig>();

        public MapNodeConfig GetNode(string nodeId)
        {
            for (int i = 0; i < Nodes.Count; i++)
            {
                if (Nodes[i].NodeId == nodeId) return Nodes[i];
            }
            return null;
        }

        public MapLinkConfig GetLink(string linkId)
        {
            for (int i = 0; i < Links.Count; i++)
            {
                if (Links[i].LinkId == linkId) return Links[i];
            }
            return null;
        }

        public IndustryLevelConfig GetIndustryLevel(string industryId, int level)
        {
            for (int i = 0; i < Industries.Count; i++)
            {
                if (Industries[i].IndustryId == industryId && Industries[i].Level == level)
                    return Industries[i];
            }
            return null;
        }
    }
}
