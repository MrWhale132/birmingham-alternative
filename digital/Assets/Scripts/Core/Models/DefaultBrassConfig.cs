using System.Collections.Generic;

namespace BrassEngine.Core
{
    /// <summary>
    /// Provides a ready-to-play, balanced Brass-like default board, industries, market, and deck.
    /// Users can duplicate or modify this config (or load from JSON) for their own custom rules/theme.
    /// </summary>
    public static class DefaultBrassConfig
    {
        public const string CoalMine = "coal_mine";
        public const string IronWorks = "iron_works";
        public const string Brewery = "brewery";
        public const string CottonMill = "cotton_mill";
        public const string Manufacturer = "manufacturer";
        public const string Pottery = "pottery";

        public static GameConfig Create()
        {
            var cfg = new GameConfig
            {
                ConfigId = "brass_custom_default",
                DisplayName = "Midlands Foundry (Default Brass-Like Board)",
                MinPlayers = 2,
                MaxPlayers = 4,
                StartingMoney = 17,
                StartingIncomeIndex = 10, // £0
                HandSize = 8,
                LoanAmount = 30,
                LoanIncomePenaltySteps = 3,
                CanalLinkCost = 3,
                RailSingleCost = 5,
                RailDoubleCost = 15,
                RailDoubleRequiresBeer = true,
                MaxActionsPerTurn = 2,
                FirstRoundActionsPerTurn = 1,
                Market = new MarketConfig()
            };

            // 1. Industries (Levels 1-2+ with authentic Brass-like tradeoffs)
            cfg.Industries.AddRange(new[]
            {
                // Coal Mine
                new IndustryLevelConfig { IndustryId = CoalMine, DisplayName = "Coal Mine", Level = 1, Cost = 5, CoalCost = 0, IronCost = 0, ProducesResource = ResourceType.Coal, ProducedAmount = 2, IncomeSteps = 4, VictoryPoints = 1, LinkVictoryPoints = 2, AllowedInCanalEra = true, AllowedInRailEra = false, TileCount = 1 },
                new IndustryLevelConfig { IndustryId = CoalMine, DisplayName = "Coal Mine", Level = 2, Cost = 7, CoalCost = 0, IronCost = 0, ProducesResource = ResourceType.Coal, ProducedAmount = 3, IncomeSteps = 7, VictoryPoints = 2, LinkVictoryPoints = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },
                new IndustryLevelConfig { IndustryId = CoalMine, DisplayName = "Coal Mine", Level = 3, Cost = 8, CoalCost = 0, IronCost = 1, ProducesResource = ResourceType.Coal, ProducedAmount = 4, IncomeSteps = 6, VictoryPoints = 3, LinkVictoryPoints = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },

                // Iron Works
                new IndustryLevelConfig { IndustryId = IronWorks, DisplayName = "Iron Works", Level = 1, Cost = 5, CoalCost = 1, IronCost = 0, ProducesResource = ResourceType.Iron, ProducedAmount = 4, IncomeSteps = 3, VictoryPoints = 3, LinkVictoryPoints = 1, AllowedInCanalEra = true, AllowedInRailEra = false, TileCount = 1 },
                new IndustryLevelConfig { IndustryId = IronWorks, DisplayName = "Iron Works", Level = 2, Cost = 7, CoalCost = 1, IronCost = 0, ProducesResource = ResourceType.Iron, ProducedAmount = 4, IncomeSteps = 3, VictoryPoints = 5, LinkVictoryPoints = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 1 },
                new IndustryLevelConfig { IndustryId = IronWorks, DisplayName = "Iron Works", Level = 3, Cost = 9, CoalCost = 1, IronCost = 0, ProducesResource = ResourceType.Iron, ProducedAmount = 5, IncomeSteps = 2, VictoryPoints = 7, LinkVictoryPoints = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 1 },

                // Brewery
                new IndustryLevelConfig { IndustryId = Brewery, DisplayName = "Brewery", Level = 1, Cost = 5, CoalCost = 0, IronCost = 1, ProducesResource = ResourceType.Beer, ProducedAmount = 1, IncomeSteps = 4, VictoryPoints = 4, LinkVictoryPoints = 2, AllowedInCanalEra = true, AllowedInRailEra = false, TileCount = 2 },
                new IndustryLevelConfig { IndustryId = Brewery, DisplayName = "Brewery", Level = 2, Cost = 7, CoalCost = 0, IronCost = 1, ProducesResource = ResourceType.Beer, ProducedAmount = 1, IncomeSteps = 5, VictoryPoints = 5, LinkVictoryPoints = 2, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },
                new IndustryLevelConfig { IndustryId = Brewery, DisplayName = "Brewery", Level = 3, Cost = 9, CoalCost = 0, IronCost = 1, ProducesResource = ResourceType.Beer, ProducedAmount = 2, IncomeSteps = 5, VictoryPoints = 7, LinkVictoryPoints = 2, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },

                // Cotton Mill (Sellable)
                new IndustryLevelConfig { IndustryId = CottonMill, DisplayName = "Cotton Mill", Level = 1, Cost = 12, CoalCost = 0, IronCost = 0, IncomeSteps = 5, VictoryPoints = 5, LinkVictoryPoints = 1, CanSell = true, SellBeerCost = 1, AllowedInCanalEra = true, AllowedInRailEra = false, TileCount = 2 },
                new IndustryLevelConfig { IndustryId = CottonMill, DisplayName = "Cotton Mill", Level = 2, Cost = 14, CoalCost = 1, IronCost = 0, IncomeSteps = 4, VictoryPoints = 5, LinkVictoryPoints = 2, CanSell = true, SellBeerCost = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },
                new IndustryLevelConfig { IndustryId = CottonMill, DisplayName = "Cotton Mill", Level = 3, Cost = 16, CoalCost = 1, IronCost = 1, IncomeSteps = 3, VictoryPoints = 9, LinkVictoryPoints = 1, CanSell = true, SellBeerCost = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },

                // Manufacturer (Sellable)
                new IndustryLevelConfig { IndustryId = Manufacturer, DisplayName = "Manufacturer", Level = 1, Cost = 8, CoalCost = 1, IronCost = 0, IncomeSteps = 5, VictoryPoints = 3, LinkVictoryPoints = 2, CanSell = true, SellBeerCost = 1, AllowedInCanalEra = true, AllowedInRailEra = false, TileCount = 2 },
                new IndustryLevelConfig { IndustryId = Manufacturer, DisplayName = "Manufacturer", Level = 2, Cost = 10, CoalCost = 0, IronCost = 1, IncomeSteps = 1, VictoryPoints = 5, LinkVictoryPoints = 1, CanSell = true, SellBeerCost = 0, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },
                new IndustryLevelConfig { IndustryId = Manufacturer, DisplayName = "Manufacturer", Level = 3, Cost = 12, CoalCost = 2, IronCost = 0, IncomeSteps = 4, VictoryPoints = 4, LinkVictoryPoints = 0, CanSell = true, SellBeerCost = 0, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 2 },

                // Pottery (Sellable)
                new IndustryLevelConfig { IndustryId = Pottery, DisplayName = "Pottery", Level = 1, Cost = 17, CoalCost = 0, IronCost = 1, IncomeSteps = 5, VictoryPoints = 10, LinkVictoryPoints = 1, CanSell = true, SellBeerCost = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 1 },
                new IndustryLevelConfig { IndustryId = Pottery, DisplayName = "Pottery", Level = 2, Cost = 0, CoalCost = 1, IronCost = 0, IncomeSteps = 1, VictoryPoints = 1, LinkVictoryPoints = 1, CanSell = true, SellBeerCost = 1, AllowedInCanalEra = true, AllowedInRailEra = true, TileCount = 1 }
            });

            // 2. Map Nodes (8 cities + 2 merchant ports)
            cfg.Nodes.AddRange(new[]
            {
                MakeCity("birmingham", "Birmingham", 0.50f, 0.50f,
                    Slot("birm_1", CottonMill, Manufacturer),
                    Slot("birm_2", Manufacturer, IronWorks),
                    Slot("birm_3", CottonMill, Pottery)),
                MakeCity("coventry", "Coventry", 0.72f, 0.56f,
                    Slot("cov_1", Pottery, Manufacturer),
                    Slot("cov_2", IronWorks, CoalMine)),
                MakeCity("dudley", "Dudley", 0.34f, 0.48f,
                    Slot("dud_1", CoalMine),
                    Slot("dud_2", IronWorks)),
                MakeCity("wolverhampton", "Wolverhampton", 0.30f, 0.30f,
                    Slot("wolv_1", Manufacturer, CottonMill),
                    Slot("wolv_2", CoalMine, Brewery)),
                MakeCity("walsall", "Walsall", 0.46f, 0.28f,
                    Slot("wal_1", IronWorks, Manufacturer),
                    Slot("wal_2", Brewery)),
                MakeCity("burton", "Burton", 0.66f, 0.24f,
                    Slot("bur_1", Brewery),
                    Slot("bur_2", Manufacturer, CoalMine)),
                MakeCity("worcester", "Worcester", 0.32f, 0.74f,
                    Slot("wor_1", CottonMill),
                    Slot("wor_2", Brewery, Pottery)),
                MakeCity("redditch", "Redditch", 0.54f, 0.74f,
                    Slot("red_1", Manufacturer, CoalMine),
                    Slot("red_2", IronWorks)),
                MakeMerchant("port_north", "Nottingham Port", 0.84f, 0.22f, 2,
                    MerchantRewardType.VictoryPoints, 3,
                    MerchantTile("mt_n1", CottonMill, Manufacturer),
                    MerchantTile("mt_n2", Pottery)),
                MakeMerchant("port_south", "Gloucester Port", 0.16f, 0.82f, 2,
                    MerchantRewardType.Money, 5,
                    MerchantTile("mt_s1", CottonMill, Pottery),
                    MerchantTile("mt_s2")) // Empty merchant tile -> no beer for this slot
            });

            // 3. Map Links
            cfg.Links.AddRange(new[]
            {
                Link("l_birm_cov", "birmingham", "coventry", LinkEraMask.Both),
                Link("l_birm_dud", "birmingham", "dudley", LinkEraMask.Both),
                Link("l_birm_wal", "birmingham", "walsall", LinkEraMask.Both),
                Link("l_birm_red", "birmingham", "redditch", LinkEraMask.CanalOnly),
                Link("l_dud_wolv", "dudley", "wolverhampton", LinkEraMask.Both),
                Link("l_wolv_wal", "wolverhampton", "walsall", LinkEraMask.Both),
                Link("l_wal_bur", "walsall", "burton", LinkEraMask.Both),
                Link("l_bur_cov", "burton", "coventry", LinkEraMask.RailOnly),
                Link("l_bur_portN", "burton", "port_north", LinkEraMask.Both),
                Link("l_cov_portN", "coventry", "port_north", LinkEraMask.Both),
                Link("l_dud_wor", "dudley", "worcester", LinkEraMask.CanalOnly),
                Link("l_wor_red", "worcester", "redditch", LinkEraMask.Both),
                Link("l_red_cov", "redditch", "coventry", LinkEraMask.RailOnly),
                Link("l_wor_portS", "worcester", "port_south", LinkEraMask.Both)
            });

            // 4. Deck (Location + Industry cards)
            string[] cityIds = { "birmingham", "coventry", "dudley", "wolverhampton", "walsall", "burton", "worcester", "redditch" };
            foreach (var city in cityIds)
            {
                cfg.Deck.Add(new CardConfig { Kind = CardKind.Location, TargetId = city, Count = 2 });
            }
            cfg.Deck.Add(new CardConfig { Kind = CardKind.Industry, TargetId = CoalMine, Count = 3 });
            cfg.Deck.Add(new CardConfig { Kind = CardKind.Industry, TargetId = IronWorks, Count = 3 });
            cfg.Deck.Add(new CardConfig { Kind = CardKind.Industry, TargetId = Brewery, Count = 3 });
            cfg.Deck.Add(new CardConfig { Kind = CardKind.Industry, TargetId = CottonMill, Count = 3 });
            cfg.Deck.Add(new CardConfig { Kind = CardKind.Industry, TargetId = Manufacturer, Count = 4 });
            cfg.Deck.Add(new CardConfig { Kind = CardKind.Industry, TargetId = Pottery, Count = 2 });

            return cfg;
        }

        private static MapNodeConfig MakeCity(string id, string name, float x, float y, params SlotConfig[] slots)
        {
            return new MapNodeConfig
            {
                NodeId = id,
                Name = name,
                IsMerchant = false,
                X = x,
                Y = y,
                Slots = new List<SlotConfig>(slots)
            };
        }

        private static MapNodeConfig MakeMerchant(string id, string name, float x, float y, int linkVp, MerchantRewardType rewardType, int rewardAmount, params MerchantTileConfig[] tiles)
        {
            var accepted = new List<string>();
            for (int i = 0; i < tiles.Length; i++)
            {
                for (int j = 0; j < tiles[i].AcceptedIndustries.Count; j++)
                {
                    string ind = tiles[i].AcceptedIndustries[j];
                    if (!string.IsNullOrEmpty(ind) && !accepted.Contains(ind))
                        accepted.Add(ind);
                }
            }

            return new MapNodeConfig
            {
                NodeId = id,
                Name = name,
                IsMerchant = true,
                MerchantLinkVp = linkVp,
                MerchantRewardType = rewardType,
                MerchantRewardAmount = rewardAmount,
                X = x,
                Y = y,
                MerchantAcceptedIndustries = accepted,
                MerchantTiles = new List<MerchantTileConfig>(tiles)
            };
        }

        private static MerchantTileConfig MerchantTile(string id, params string[] acceptedIndustries)
        {
            return new MerchantTileConfig
            {
                TileId = id,
                AcceptedIndustries = new List<string>(acceptedIndustries)
            };
        }

        private static SlotConfig Slot(string id, params string[] allowed)
        {
            return new SlotConfig
            {
                SlotId = id,
                AllowedIndustries = new List<string>(allowed)
            };
        }

        private static MapLinkConfig Link(string id, string a, string b, LinkEraMask mask)
        {
            return new MapLinkConfig
            {
                LinkId = id,
                NodeA = a,
                NodeB = b,
                AllowedEras = mask
            };
        }
    }
}
