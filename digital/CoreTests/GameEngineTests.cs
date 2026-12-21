using System.Collections.Generic;
using BrassEngine.Core;
using Xunit;

namespace CoreTests
{
    public class GameEngineTests
    {
        [Fact]
        public void CreateNewGame_InitializesPlayersAndHands()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            Assert.Equal(GamePhase.Playing, state.Phase);
            Assert.Equal(Era.Canal, state.Era);
            Assert.Equal(1, state.Round);
            Assert.Equal(1, state.ActionsRemainingThisTurn);
            Assert.Equal(2, state.Players.Count);
            Assert.Equal(8, state.Players[0].Hand.Count);
            Assert.Equal(8, state.Players[1].Hand.Count);
            Assert.Equal(17, state.Players[0].Money);
        }

        [Fact]
        public void RoundOne_ReordersTurnByMoneySpent()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            // Give Alice a wild card and build in dudley (costs £5 for Coal Mine L1)
            state.Players[0].Hand[0] = new Card { CardId = "test_wild", Kind = CardKind.WildLocation };
            var res1 = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Build,
                CardId = "test_wild",
                SlotId = "dud_1",
                IndustryId = DefaultBrassConfig.CoalMine
            });
            Assert.True(res1.Success, res1.Error);
            state = res1.State;

            // Bob passes (spent £0)
            var res2 = GameEngine.ApplyAction(state, cfg, 1, new PlayerAction
            {
                Type = ActionType.Pass,
                CardId = state.Players[1].Hand[0].CardId
            });
            Assert.True(res2.Success, res2.Error);
            state = res2.State;

            // Round 2: Bob spent £0 < Alice £5, so Bob goes first with 2 actions!
            Assert.Equal(2, state.Round);
            Assert.Equal(1, state.CurrentPlayerId);
            Assert.Equal(2, state.ActionsRemainingThisTurn);
        }

        [Fact]
        public void LoanAction_AddsMoneyAndDropsIncomeThreeLevels()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            var res = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Loan,
                CardId = state.Players[0].Hand[0].CardId
            });
            Assert.True(res.Success, res.Error);
            var alice = res.State.GetPlayer(0);
            Assert.Equal(47, alice.Money);
            Assert.Equal(-3, IncomeTrack.GetIncomeValue(alice.IncomeIndex));
            Assert.Equal(1, alice.LoansTaken);
        }

        [Fact]
        public void DevelopAction_ConsumesIronAndRemovesLowestLevel()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            int initialMarketIron = state.MarketIron;
            int beforeCount = state.Players[0].GetStack(DefaultBrassConfig.CottonMill).RemainingLevels.Count;

            var res = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Develop,
                CardId = state.Players[0].Hand[0].CardId,
                DevelopIndustryIds = new List<string> { DefaultBrassConfig.CottonMill }
            });

            Assert.True(res.Success, res.Error);
            Assert.Equal(initialMarketIron - 1, res.State.MarketIron);
            Assert.Equal(beforeCount - 1, res.State.GetPlayer(0).GetStack(DefaultBrassConfig.CottonMill).RemainingLevels.Count);
        }

        [Fact]
        public void ScoutAction_GrantsWildLocationAndWildIndustry()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            var c0 = state.Players[0].Hand[0].CardId;
            var c1 = state.Players[0].Hand[1].CardId;
            var c2 = state.Players[0].Hand[2].CardId;

            var res = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Scout,
                CardId = c0,
                ScoutExtraDiscardCardIds = new List<string> { c1, c2 }
            });

            Assert.True(res.Success, res.Error);
            var hand = res.State.GetPlayer(0).Hand;
            Assert.Contains(hand, c => c.Kind == CardKind.WildLocation);
            Assert.Contains(hand, c => c.Kind == CardKind.WildIndustry);
        }

        [Fact]
        public void SellAction_RequiresMerchantConnectionAndBeer_FlipsTile()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            // Place Alice's Cotton Mill L1 in Worcester and a Brewery L1 in Worcester, plus link to Gloucester Port
            state.GetSlot("wor_1").Tile = new PlacedTile
            {
                TileId = "t1",
                OwnerPlayerId = 0,
                IndustryId = DefaultBrassConfig.CottonMill,
                Level = 1,
                IsFlipped = false
            };
            state.GetSlot("wor_2").Tile = new PlacedTile
            {
                TileId = "t2",
                OwnerPlayerId = 0,
                IndustryId = DefaultBrassConfig.Brewery,
                Level = 1,
                IsFlipped = false,
                RemainingResource = 1
            };
            state.GetLinkState("l_wor_portS").IsBuilt = true;
            state.GetLinkState("l_wor_portS").OwnerPlayerId = 0;

            // Mark Merchant Beer on port_south as already used so Brewery beer is consumed
            var southPort = state.MerchantPorts.Find(p => p.NodeId == "port_south");
            if (southPort != null) southPort.BeerCount = 0;

            var res = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Sell,
                CardId = state.Players[0].Hand[0].CardId,
                SellSlotIds = new List<string> { "wor_1" }
            });

            Assert.True(res.Success, res.Error);
            Assert.True(res.State.GetSlot("wor_1").Tile.IsFlipped);
            Assert.True(res.State.GetSlot("wor_2").Tile.IsFlipped); // Beer depleted -> Brewery also flipped!
        }

        [Fact]
        public void SellAction_UsesPortBeerAndGrantsPortReward()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            // port_south has 1 non-empty tile (mt_s1) and 1 empty tile (mt_s2) -> BeerCount should be 1!
            var southBefore = state.MerchantPorts.Find(p => p.NodeId == "port_south");
            Assert.NotNull(southBefore);
            Assert.Equal(1, southBefore.BeerCount);

            // Place Alice's Cotton Mill L1 in Worcester and link to Gloucester Port (no Brewery needed!)
            state.GetSlot("wor_1").Tile = new PlacedTile
            {
                TileId = "t1",
                OwnerPlayerId = 0,
                IndustryId = DefaultBrassConfig.CottonMill,
                Level = 1,
                IsFlipped = false
            };
            state.GetLinkState("l_wor_portS").IsBuilt = true;
            state.GetLinkState("l_wor_portS").OwnerPlayerId = 0;

            int moneyBefore = state.Players[0].Money;
            var res = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Sell,
                CardId = state.Players[0].Hand[0].CardId,
                SellSlotIds = new List<string> { "wor_1" }
            });

            Assert.True(res.Success, res.Error);
            Assert.True(res.State.GetSlot("wor_1").Tile.IsFlipped);
            Assert.Equal(moneyBefore + 5, res.State.GetPlayer(0).Money); // port_south grants +£5
            var southAfter = res.State.MerchantPorts.Find(p => p.NodeId == "port_south");
            Assert.NotNull(southAfter);
            Assert.Equal(0, southAfter.BeerCount);
        }

        [Fact]
        public void SellAction_ExplicitBeerSource_OwnAnywhereAndConnectedOpponent()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            // Alice's Cotton Mill in Worcester linked to Gloucester Port
            state.GetSlot("wor_1").Tile = new PlacedTile
            {
                TileId = "t_cm",
                OwnerPlayerId = 0,
                IndustryId = DefaultBrassConfig.CottonMill,
                Level = 1,
                IsFlipped = false
            };
            state.GetLinkState("l_wor_portS").IsBuilt = true;
            state.GetLinkState("l_wor_portS").OwnerPlayerId = 0;

            // Alice's own Brewery in Burton (COMPLETELY DISCONNECTED from Worcester!)
            state.GetSlot("bur_1").Tile = new PlacedTile
            {
                TileId = "t_own_brew",
                OwnerPlayerId = 0,
                IndustryId = DefaultBrassConfig.Brewery,
                Level = 1,
                IsFlipped = false,
                RemainingResource = 1
            };

            // Bob's Brewery in Walsall, connected to Worcester via Bob's links? No, let's test own disconnected Brewery first!
            var resOwn = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Sell,
                CardId = state.Players[0].Hand[0].CardId,
                SellSlotIds = new List<string> { "wor_1" },
                BeerSourceSlotId = "bur_1"
            });
            Assert.True(resOwn.Success, resOwn.Error);
            Assert.True(resOwn.State.GetSlot("bur_1").Tile.IsFlipped);

            // Now test opponent's Brewery connected via links owned by another player
            state.GetSlot("wor_1").Tile.IsFlipped = false;
            state.GetSlot("bur_1").Tile = null;
            state.GetSlot("dud_2").Tile = null;
            state.GetSlot("wolv_2").Tile = new PlacedTile
            {
                TileId = "t_bob_brew",
                OwnerPlayerId = 1,
                IndustryId = DefaultBrassConfig.Brewery,
                Level = 1,
                IsFlipped = false,
                RemainingResource = 1
            };
            // Connected path Worcester <-> Dudley <-> Wolverhampton owned by Player 1 (Bob)
            state.GetLinkState("l_dud_wor").IsBuilt = true;
            state.GetLinkState("l_dud_wor").OwnerPlayerId = 1;
            state.GetLinkState("l_dud_wolv").IsBuilt = true;
            state.GetLinkState("l_dud_wolv").OwnerPlayerId = 1;

            var resOpp = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Sell,
                CardId = state.Players[0].Hand[0].CardId,
                SellSlotIds = new List<string> { "wor_1" },
                BeerSourceSlotId = "wolv_2"
            });
            Assert.True(resOpp.Success, resOpp.Error);
            Assert.True(resOpp.State.GetSlot("wolv_2").Tile.IsFlipped);
        }

        [Fact]
        public void NetworkAction_EnforcesCanalOnlyAndRailOnlyLinks()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            // Canal Era: RailOnly link (l_bur_cov) must fail
            var failRail = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Network,
                CardId = state.Players[0].Hand[0].CardId,
                LinkId = "l_bur_cov"
            });
            Assert.False(failRail.Success);

            // Canal Era: CanalOnly link (l_birm_red) must succeed
            var okCanal = GameEngine.ApplyAction(state, cfg, 0, new PlayerAction
            {
                Type = ActionType.Network,
                CardId = state.Players[0].Hand[0].CardId,
                LinkId = "l_birm_red"
            });
            Assert.True(okCanal.Success, okCanal.Error);

            // Rail Era: CanalOnly link (l_dud_wor) must fail
            var railState = okCanal.State.Clone();
            railState.Era = Era.Rail;
            railState.CurrentTurnOrderIndex = 0;
            railState.Players[0].Money = 30;
            var failCanal = GameEngine.ApplyAction(railState, cfg, 0, new PlayerAction
            {
                Type = ActionType.Network,
                CardId = railState.Players[0].Hand[0].CardId,
                LinkId = "l_dud_wor"
            });
            Assert.False(failCanal.Success);
        }

        [Fact]
        public void PlayerViewState_RedactsOpponentsHands()
        {
            var cfg = DefaultBrassConfig.Create();
            var state = GameEngine.CreateNewGame(cfg, new List<string> { "Alice", "Bob" }, seed: 42);

            var viewForBob = PlayerViewState.FromGameState(state, 1);
            Assert.Equal(1, viewForBob.ViewerPlayerId);
            Assert.Equal(8, viewForBob.MyHand.Count);
            Assert.Equal(state.Players[1].Hand[0].CardId, viewForBob.MyHand[0].CardId);
            Assert.Equal(8, viewForBob.Players[0].HandCount);
        }
    }
}
