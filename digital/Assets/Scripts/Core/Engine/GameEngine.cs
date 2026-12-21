using System;
using System.Collections.Generic;

namespace BrassEngine.Core
{
    public static class GameEngine
    {
        private static readonly string[] PlayerColors = { "#D9534F", "#337AB7", "#F0AD4E", "#5CB85C" };

        public static GameState CreateNewGame(GameConfig config, List<string> playerNames, int seed = 12345)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (playerNames == null || playerNames.Count < config.MinPlayers || playerNames.Count > config.MaxPlayers)
                throw new ArgumentException($"Player count must be between {config.MinPlayers} and {config.MaxPlayers}.");

            var state = new GameState
            {
                ConfigId = config.ConfigId,
                Phase = GamePhase.Playing,
                Era = Era.Canal,
                Round = 1,
                CurrentTurnOrderIndex = 0,
                ActionsRemainingThisTurn = config.FirstRoundActionsPerTurn,
                MarketCoal = config.Market.InitialCoalStock,
                MarketIron = config.Market.InitialIronStock,
                RngState = seed == 0 ? 1 : seed
            };

            // Initialize board slots
            for (int i = 0; i < config.Nodes.Count; i++)
            {
                var node = config.Nodes[i];
                for (int s = 0; s < node.Slots.Count; s++)
                {
                    state.Slots.Add(new SlotState
                    {
                        SlotId = node.Slots[s].SlotId,
                        NodeId = node.NodeId,
                        Tile = null
                    });
                }

                if (node.IsMerchant)
                {
                    int nonEmptyTiles = 0;
                    if (node.MerchantTiles != null)
                    {
                        int count = Math.Min(2, node.MerchantTiles.Count);
                        for (int m = 0; m < count; m++)
                        {
                            var mt = node.MerchantTiles[m];
                            var tileState = new MerchantTileState
                            {
                                TileId = mt.TileId,
                                NodeId = node.NodeId,
                                AcceptedIndustries = new List<string>(mt.AcceptedIndustries)
                            };
                            state.MerchantTiles.Add(tileState);
                            if (!tileState.IsEmpty) nonEmptyTiles++;
                        }
                    }

                    state.MerchantPorts.Add(new MerchantPortState
                    {
                        NodeId = node.NodeId,
                        BeerCount = nonEmptyTiles,
                        RewardType = node.MerchantRewardType,
                        RewardAmount = node.MerchantRewardAmount
                    });
                }
            }

            // Initialize links
            for (int i = 0; i < config.Links.Count; i++)
            {
                state.Links.Add(new LinkState
                {
                    LinkId = config.Links[i].LinkId,
                    IsBuilt = false,
                    OwnerPlayerId = -1,
                    EraBuilt = Era.Canal
                });
            }

            // Initialize players
            for (int p = 0; p < playerNames.Count; p++)
            {
                var player = new PlayerState
                {
                    PlayerId = p,
                    Name = string.IsNullOrWhiteSpace(playerNames[p]) ? $"Player {p + 1}" : playerNames[p],
                    ColorHex = PlayerColors[p % PlayerColors.Length],
                    Money = config.StartingMoney,
                    IncomeIndex = config.StartingIncomeIndex,
                    VictoryPoints = 0,
                    SpentThisRound = 0,
                    LoansTaken = 0
                };

                // Build industry stacks
                var stackMap = new Dictionary<string, PlayerIndustryStack>();
                for (int i = 0; i < config.Industries.Count; i++)
                {
                    var ind = config.Industries[i];
                    if (!stackMap.TryGetValue(ind.IndustryId, out var stack))
                    {
                        stack = new PlayerIndustryStack { IndustryId = ind.IndustryId };
                        stackMap[ind.IndustryId] = stack;
                        player.IndustryStacks.Add(stack);
                    }
                    for (int c = 0; c < ind.TileCount; c++)
                    {
                        stack.RemainingLevels.Add(ind.Level);
                    }
                }
                for (int i = 0; i < player.IndustryStacks.Count; i++)
                {
                    player.IndustryStacks[i].RemainingLevels.Sort();
                }

                state.Players.Add(player);
                state.TurnOrder.Add(p);
            }

            BuildAndDealDeck(state, config);
            state.ActionLog.Add($"Game started with {playerNames.Count} players (Canal Era, Round 1).");
            return state;
        }

        public static ActionResult ApplyAction(GameState currentState, GameConfig config, int playerId, PlayerAction action)
        {
            if (currentState == null || config == null || action == null)
                return ActionResult.Fail("Invalid arguments.");

            if (currentState.Phase != GamePhase.Playing)
                return ActionResult.Fail("Game is not currently in Playing phase.");

            if (currentState.CurrentPlayerId != playerId)
                return ActionResult.Fail("It is not your turn.");

            var state = currentState.Clone();
            var player = state.GetPlayer(playerId);
            if (player == null)
                return ActionResult.Fail("Player not found.");

            // Every action requires discarding 1 card from hand
            if (string.IsNullOrEmpty(action.CardId))
                return ActionResult.Fail("You must select a card to discard for this action.");

            var card = RemoveCardFromHand(player, action.CardId);
            if (card == null)
                return ActionResult.Fail("Selected card is not in your hand.");

            player.Discard.Add(card);

            string err = null;
            switch (action.Type)
            {
                case ActionType.Build:
                    err = ExecuteBuild(state, config, player, card, action);
                    break;
                case ActionType.Network:
                    err = ExecuteNetwork(state, config, player, action);
                    break;
                case ActionType.Develop:
                    err = ExecuteDevelop(state, config, player, action);
                    break;
                case ActionType.Sell:
                    err = ExecuteSell(state, config, player, action);
                    break;
                case ActionType.Loan:
                    err = ExecuteLoan(state, config, player);
                    break;
                case ActionType.Scout:
                    err = ExecuteScout(state, config, player, card, action);
                    break;
                case ActionType.Pass:
                    state.ActionLog.Add($"{player.Name} passed.");
                    break;
                default:
                    err = "Unknown action type.";
                    break;
            }

            if (err != null)
                return ActionResult.Fail(err);

            AdvanceTurnOrRound(state, config);
            return ActionResult.Ok(state);
        }

        private static string ExecuteBuild(GameState state, GameConfig config, PlayerState player, Card card, PlayerAction action)
        {
            var slot = state.GetSlot(action.SlotId);
            if (slot == null) return "Invalid board slot.";

            var nodeCfg = config.GetNode(slot.NodeId);
            if (nodeCfg == null) return "Invalid node.";

            SlotConfig slotCfg = null;
            for (int i = 0; i < nodeCfg.Slots.Count; i++)
            {
                if (nodeCfg.Slots[i].SlotId == slot.SlotId)
                {
                    slotCfg = nodeCfg.Slots[i];
                    break;
                }
            }
            if (slotCfg == null) return "Slot configuration not found.";

            if (string.IsNullOrEmpty(action.IndustryId)) return "Industry must be specified.";
            if (!slotCfg.AllowedIndustries.Contains(action.IndustryId))
                return $"Slot {slot.SlotId} does not allow {action.IndustryId}.";

            // Check card legality
            bool hasPresence = NetworkGraph.PlayerHasAnyBoardPresence(state, player.PlayerId);
            if (card.Kind == CardKind.Location)
            {
                if (card.TargetId != slot.NodeId)
                    return "Location card does not match target city.";
            }
            else if (card.Kind == CardKind.Industry)
            {
                if (card.TargetId != action.IndustryId)
                    return "Industry card does not match selected industry.";
                if (hasPresence && !NetworkGraph.IsInPlayerNetwork(state, config, player.PlayerId, slot.NodeId))
                    return "City is not in your network (required when using an Industry card after your first tile).";
            }
            else if (card.Kind == CardKind.WildLocation)
            {
                // Valid for any location
            }
            else if (card.Kind == CardKind.WildIndustry)
            {
                if (hasPresence && !NetworkGraph.IsInPlayerNetwork(state, config, player.PlayerId, slot.NodeId))
                    return "City is not in your network.";
            }

            // Check slot occupancy / overbuilding
            if (slot.Tile != null)
            {
                if (slot.Tile.OwnerPlayerId != player.PlayerId)
                    return "Cannot overbuild another player's tile.";
            }

            // Check player's industry stack
            var stack = player.GetStack(action.IndustryId);
            if (stack == null || stack.RemainingLevels.Count == 0)
                return $"No remaining {action.IndustryId} tiles on your player mat.";

            int nextLevel = stack.RemainingLevels[0];
            if (slot.Tile != null && nextLevel <= slot.Tile.Level)
                return "Overbuilding requires a higher-level tile.";

            var indCfg = config.GetIndustryLevel(action.IndustryId, nextLevel);
            if (indCfg == null) return "Industry level config missing.";

            if (state.Era == Era.Canal && !indCfg.AllowedInCanalEra)
                return $"{indCfg.DisplayName} Level {nextLevel} cannot be built in Canal Era.";
            if (state.Era == Era.Rail && !indCfg.AllowedInRailEra)
                return $"{indCfg.DisplayName} Level {nextLevel} cannot be built in Rail Era.";

            // Canal era: max 1 tile per player per city
            if (state.Era == Era.Canal && slot.Tile == null)
            {
                for (int i = 0; i < state.Slots.Count; i++)
                {
                    var s = state.Slots[i];
                    if (s.NodeId == slot.NodeId && s.Tile != null && s.Tile.OwnerPlayerId == player.PlayerId)
                        return "In Canal Era, you can only have one industry tile per city.";
                }
            }

            // Pay base money cost
            if (!TrySpendMoney(player, indCfg.Cost))
                return $"Not enough money (need £{indCfg.Cost}).";

            // Consume Coal & Iron
            string resErr = ConsumeCoal(state, config, player, slot.NodeId, indCfg.CoalCost);
            if (resErr != null) return resErr;

            resErr = ConsumeIron(state, config, player, indCfg.IronCost);
            if (resErr != null) return resErr;

            // Place tile
            stack.RemainingLevels.RemoveAt(0);
            var placed = new PlacedTile
            {
                TileId = $"tile_{state.NextTileSequence++}",
                OwnerPlayerId = player.PlayerId,
                IndustryId = indCfg.IndustryId,
                Level = indCfg.Level,
                IsFlipped = false,
                RemainingResource = indCfg.ProducedAmount
            };
            slot.Tile = placed;

            // Auto-sell Coal or Iron to market if applicable
            if (indCfg.ProducesResource == ResourceType.Coal && NetworkGraph.IsConnectedToMerchant(state, config, slot.NodeId))
            {
                while (placed.RemainingResource > 0 && state.MarketCoal < config.Market.MaxCoalStock)
                {
                    placed.RemainingResource--;
                    state.MarketCoal++;
                    player.Money += config.Market.GetCoalSellPrice(state.MarketCoal);
                }
                if (placed.RemainingResource == 0)
                    FlipTile(state, config, placed);
            }
            else if (indCfg.ProducesResource == ResourceType.Iron)
            {
                while (placed.RemainingResource > 0 && state.MarketIron < config.Market.MaxIronStock)
                {
                    placed.RemainingResource--;
                    state.MarketIron++;
                    player.Money += config.Market.GetIronSellPrice(state.MarketIron);
                }
                if (placed.RemainingResource == 0)
                    FlipTile(state, config, placed);
            }

            state.ActionLog.Add($"{player.Name} built {indCfg.DisplayName} (L{indCfg.Level}) in {nodeCfg.Name}.");
            return null;
        }

        private static string ExecuteNetwork(GameState state, GameConfig config, PlayerState player, PlayerAction action)
        {
            if (string.IsNullOrEmpty(action.LinkId))
                return "Must specify a link to build.";

            string err1 = BuildSingleLink(state, config, player, action.LinkId);
            if (err1 != null) return err1;

            if (!string.IsNullOrEmpty(action.SecondLinkId))
            {
                if (state.Era != Era.Rail)
                    return "Building two links in one action is only allowed in the Rail Era.";
                if (action.SecondLinkId == action.LinkId)
                    return "Cannot build the same link twice.";

                int extraCost = config.RailDoubleCost - config.RailSingleCost;
                if (!TrySpendMoney(player, extraCost))
                    return $"Not enough money for second rail link (need £{extraCost} extra).";

                if (config.RailDoubleRequiresBeer)
                {
                    var link2Cfg = config.GetLink(action.SecondLinkId);
                    if (link2Cfg == null) return "Invalid second link.";
                    string beerErr = ConsumeBeer(state, config, player, link2Cfg.NodeA, 1);
                    if (beerErr != null)
                        beerErr = ConsumeBeer(state, config, player, link2Cfg.NodeB, 1);
                    if (beerErr != null) return beerErr;
                }

                string err2 = BuildSingleLink(state, config, player, action.SecondLinkId, chargeMoney: false);
                if (err2 != null) return err2;
            }

            return null;
        }

        private static string BuildSingleLink(GameState state, GameConfig config, PlayerState player, string linkId, bool chargeMoney = true)
        {
            var linkState = state.GetLinkState(linkId);
            var linkCfg = config.GetLink(linkId);
            if (linkState == null || linkCfg == null) return "Invalid link.";
            if (linkState.IsBuilt) return "Link is already built.";

            if (state.Era == Era.Canal && (linkCfg.AllowedEras & LinkEraMask.CanalOnly) == 0)
                return "This link is Rail-only and cannot be built in Canal Era.";
            if (state.Era == Era.Rail && (linkCfg.AllowedEras & LinkEraMask.RailOnly) == 0)
                return "This link is Canal-only and cannot be built in Rail Era.";

            bool hasPresence = NetworkGraph.PlayerHasAnyBoardPresence(state, player.PlayerId);
            if (hasPresence)
            {
                bool connectedA = NetworkGraph.IsInPlayerNetwork(state, config, player.PlayerId, linkCfg.NodeA);
                bool connectedB = NetworkGraph.IsInPlayerNetwork(state, config, player.PlayerId, linkCfg.NodeB);
                if (!connectedA && !connectedB)
                    return "Link must connect to your existing network.";
            }

            if (chargeMoney)
            {
                int cost = state.Era == Era.Canal ? config.CanalLinkCost : config.RailSingleCost;
                if (!TrySpendMoney(player, cost))
                    return $"Not enough money for link (need £{cost}).";
            }

            if (state.Era == Era.Rail)
            {
                string coalErr = ConsumeCoal(state, config, player, linkCfg.NodeA, 1);
                if (coalErr != null)
                    coalErr = ConsumeCoal(state, config, player, linkCfg.NodeB, 1);
                if (coalErr != null) return coalErr;
            }

            linkState.IsBuilt = true;
            linkState.OwnerPlayerId = player.PlayerId;
            linkState.EraBuilt = state.Era;
            state.ActionLog.Add($"{player.Name} built {state.Era} link {linkCfg.NodeA} <-> {linkCfg.NodeB}.");
            return null;
        }

        private static string ExecuteDevelop(GameState state, GameConfig config, PlayerState player, PlayerAction action)
        {
            if (action.DevelopIndustryIds == null || action.DevelopIndustryIds.Count < 1 || action.DevelopIndustryIds.Count > 2)
                return "Develop requires 1 or 2 industry stacks.";

            for (int i = 0; i < action.DevelopIndustryIds.Count; i++)
            {
                string indId = action.DevelopIndustryIds[i];
                var stack = player.GetStack(indId);
                if (stack == null || stack.RemainingLevels.Count == 0)
                    return $"No remaining tiles in {indId} stack to develop.";

                string ironErr = ConsumeIron(state, config, player, 1);
                if (ironErr != null) return ironErr;

                int removedLevel = stack.RemainingLevels[0];
                stack.RemainingLevels.RemoveAt(0);
                state.ActionLog.Add($"{player.Name} developed {indId} (removed L{removedLevel}).");
            }
            return null;
        }

        private static string ExecuteSell(GameState state, GameConfig config, PlayerState player, PlayerAction action)
        {
            if (action.SellSlotIds == null || action.SellSlotIds.Count == 0)
                return "Select at least one industry tile to sell.";

            for (int i = 0; i < action.SellSlotIds.Count; i++)
            {
                var slot = state.GetSlot(action.SellSlotIds[i]);
                if (slot == null || slot.Tile == null)
                    return "Selected slot has no tile.";
                if (slot.Tile.OwnerPlayerId != player.PlayerId)
                    return "You can only sell your own tiles.";
                if (slot.Tile.IsFlipped)
                    return "Tile is already flipped.";

                var indCfg = config.GetIndustryLevel(slot.Tile.IndustryId, slot.Tile.Level);
                if (indCfg == null || !indCfg.CanSell)
                    return $"{slot.Tile.IndustryId} cannot be sold.";

                if (!NetworkGraph.IsConnectedToMerchant(state, config, slot.NodeId, slot.Tile.IndustryId))
                    return $"Tile in {slot.NodeId} is not connected to an accepting Merchant port.";

                if (indCfg.SellBeerCost > 0)
                {
                    int remainingBeer = indCfg.SellBeerCost;

                    if (!string.IsNullOrEmpty(action.BeerSourcePortNodeId))
                    {
                        var ports = NetworkGraph.GetConnectedMerchantPortsAccepting(state, config, slot.NodeId, slot.Tile.IndustryId);
                        MerchantPortState chosenPort = null;
                        for (int p = 0; p < ports.Count; p++)
                        {
                            if (ports[p].NodeId == action.BeerSourcePortNodeId)
                            {
                                chosenPort = ports[p];
                                break;
                            }
                        }
                        if (chosenPort == null)
                            return $"Port {action.BeerSourcePortNodeId} is not connected or does not accept {slot.Tile.IndustryId}.";
                        if (chosenPort.BeerCount <= 0)
                            return $"Port {action.BeerSourcePortNodeId} has no Beer left.";

                        chosenPort.BeerCount--;
                        remainingBeer--;
                        GrantMerchantReward(state, player, chosenPort);
                    }
                    else if (!string.IsNullOrEmpty(action.BeerSourceSlotId))
                    {
                        var beerSlot = state.GetSlot(action.BeerSourceSlotId);
                        if (beerSlot == null || beerSlot.Tile == null || beerSlot.Tile.IsFlipped || beerSlot.Tile.RemainingResource <= 0)
                            return "Selected Beer source slot has no available Beer.";
                        var beerInd = config.GetIndustryLevel(beerSlot.Tile.IndustryId, beerSlot.Tile.Level);
                        if (beerInd == null || beerInd.ProducesResource != ResourceType.Beer)
                            return "Selected slot is not a Brewery.";

                        bool isOwn = beerSlot.Tile.OwnerPlayerId == player.PlayerId;
                        if (!isOwn)
                        {
                            var reachable = NetworkGraph.GetReachableNodes(state, config, slot.NodeId);
                            if (!reachable.Contains(beerSlot.NodeId))
                                return "Opponent's Brewery must be connected by a path of built links.";
                        }

                        beerSlot.Tile.RemainingResource--;
                        remainingBeer--;
                        if (beerSlot.Tile.RemainingResource == 0)
                            FlipTile(state, config, beerSlot.Tile);
                    }
                    else
                    {
                        var ports = NetworkGraph.GetConnectedMerchantPortsAccepting(state, config, slot.NodeId, slot.Tile.IndustryId);
                        for (int p = 0; p < ports.Count && remainingBeer > 0; p++)
                        {
                            var port = ports[p];
                            if (port.BeerCount <= 0) continue;

                            port.BeerCount--;
                            remainingBeer--;
                            GrantMerchantReward(state, player, port);
                        }
                    }

                    if (remainingBeer > 0)
                    {
                        string beerErr = ConsumeBeer(state, config, player, slot.NodeId, remainingBeer);
                        if (beerErr != null) return beerErr;
                    }
                }

                FlipTile(state, config, slot.Tile);
                state.ActionLog.Add($"{player.Name} sold {indCfg.DisplayName} (L{indCfg.Level}) in {slot.NodeId}.");
            }
            return null;
        }

        private static void GrantMerchantReward(GameState state, PlayerState player, MerchantPortState port)
        {
            switch (port.RewardType)
            {
                case MerchantRewardType.Money:
                    player.Money += port.RewardAmount;
                    state.ActionLog.Add($"{player.Name} claimed {port.NodeId} Beer bonus: +£{port.RewardAmount}.");
                    break;
                case MerchantRewardType.VictoryPoints:
                    player.VictoryPoints += port.RewardAmount;
                    state.ActionLog.Add($"{player.Name} claimed {port.NodeId} Beer bonus: +{port.RewardAmount} VP.");
                    break;
                case MerchantRewardType.IncomeSteps:
                    player.IncomeIndex = IncomeTrack.Advance(player.IncomeIndex, port.RewardAmount);
                    state.ActionLog.Add($"{player.Name} claimed {port.NodeId} Beer bonus: +{port.RewardAmount} income steps.");
                    break;
                case MerchantRewardType.FreeDevelop:
                    for (int i = 0; i < player.IndustryStacks.Count; i++)
                    {
                        if (player.IndustryStacks[i].RemainingLevels.Count > 0)
                        {
                            int lvl = player.IndustryStacks[i].RemainingLevels[0];
                            player.IndustryStacks[i].RemainingLevels.RemoveAt(0);
                            state.ActionLog.Add($"{player.Name} claimed {port.NodeId} Beer bonus: free develop ({player.IndustryStacks[i].IndustryId} L{lvl}).");
                            break;
                        }
                    }
                    break;
            }
        }

        private static string ExecuteLoan(GameState state, GameConfig config, PlayerState player)
        {
            player.Money += config.LoanAmount;
            player.IncomeIndex = IncomeTrack.DropIncomeLevels(player.IncomeIndex, config.LoanIncomePenaltySteps);
            player.LoansTaken++;
            state.ActionLog.Add($"{player.Name} took a £{config.LoanAmount} loan (Income now £{IncomeTrack.GetIncomeValue(player.IncomeIndex)}).");
            return null;
        }

        private static string ExecuteScout(GameState state, GameConfig config, PlayerState player, Card primaryCard, PlayerAction action)
        {
            if (primaryCard.Kind == CardKind.WildLocation || primaryCard.Kind == CardKind.WildIndustry)
                return "Cannot scout while discarding a Wild card.";

            if (action.ScoutExtraDiscardCardIds == null || action.ScoutExtraDiscardCardIds.Count != 2)
                return "Scout requires discarding 2 additional cards.";

            for (int i = 0; i < action.ScoutExtraDiscardCardIds.Count; i++)
            {
                var extra = RemoveCardFromHand(player, action.ScoutExtraDiscardCardIds[i]);
                if (extra == null) return "Extra discard card not found in hand.";
                if (extra.Kind == CardKind.WildLocation || extra.Kind == CardKind.WildIndustry)
                    return "Cannot discard Wild cards when scouting.";
                player.Discard.Add(extra);
            }

            player.Hand.Add(new Card { CardId = $"wild_loc_{state.NextTileSequence++}", Kind = CardKind.WildLocation, TargetId = "" });
            player.Hand.Add(new Card { CardId = $"wild_ind_{state.NextTileSequence++}", Kind = CardKind.WildIndustry, TargetId = "" });
            state.ActionLog.Add($"{player.Name} scouted for Wild Location + Wild Industry cards.");
            return null;
        }

        private static string ConsumeCoal(GameState state, GameConfig config, PlayerState buyer, string targetNodeId, int amount)
        {
            if (amount <= 0) return null;

            var distances = NetworkGraph.GetNodeDistances(state, config, targetNodeId);
            for (int u = 0; u < amount; u++)
            {
                SlotState bestSlot = null;
                int bestDist = int.MaxValue;

                for (int i = 0; i < state.Slots.Count; i++)
                {
                    var s = state.Slots[i];
                    if (s.Tile == null || s.Tile.IsFlipped || s.Tile.RemainingResource <= 0) continue;
                    var ind = config.GetIndustryLevel(s.Tile.IndustryId, s.Tile.Level);
                    if (ind == null || ind.ProducesResource != ResourceType.Coal) continue;
                    if (!distances.TryGetValue(s.NodeId, out int dist)) continue;

                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestSlot = s;
                    }
                }

                if (bestSlot != null)
                {
                    bestSlot.Tile.RemainingResource--;
                    if (bestSlot.Tile.RemainingResource == 0)
                        FlipTile(state, config, bestSlot.Tile);
                }
                else
                {
                    if (!NetworkGraph.IsConnectedToMerchant(state, config, targetNodeId))
                        return "No connected Coal Mine and city is not connected to a Merchant port to buy Coal.";

                    int price = config.Market.GetCoalBuyPrice(state.MarketCoal);
                    if (!TrySpendMoney(buyer, price))
                        return $"Not enough money to buy Coal from market (need £{price}).";
                    if (state.MarketCoal > 0) state.MarketCoal--;
                }
            }
            return null;
        }

        private static string ConsumeIron(GameState state, GameConfig config, PlayerState buyer, int amount)
        {
            if (amount <= 0) return null;

            for (int u = 0; u < amount; u++)
            {
                SlotState bestSlot = null;
                for (int i = 0; i < state.Slots.Count; i++)
                {
                    var s = state.Slots[i];
                    if (s.Tile == null || s.Tile.IsFlipped || s.Tile.RemainingResource <= 0) continue;
                    var ind = config.GetIndustryLevel(s.Tile.IndustryId, s.Tile.Level);
                    if (ind == null || ind.ProducesResource != ResourceType.Iron) continue;

                    bestSlot = s;
                    break;
                }

                if (bestSlot != null)
                {
                    bestSlot.Tile.RemainingResource--;
                    if (bestSlot.Tile.RemainingResource == 0)
                        FlipTile(state, config, bestSlot.Tile);
                }
                else
                {
                    int price = config.Market.GetIronBuyPrice(state.MarketIron);
                    if (!TrySpendMoney(buyer, price))
                        return $"Not enough money to buy Iron from market (need £{price}).";
                    if (state.MarketIron > 0) state.MarketIron--;
                }
            }
            return null;
        }

        private static string ConsumeBeer(GameState state, GameConfig config, PlayerState consumer, string targetNodeId, int amount)
        {
            if (amount <= 0) return null;
            var reachable = NetworkGraph.GetReachableNodes(state, config, targetNodeId);

            for (int u = 0; u < amount; u++)
            {
                SlotState chosen = null;

                // 1. Prefer own breweries anywhere
                for (int i = 0; i < state.Slots.Count; i++)
                {
                    var s = state.Slots[i];
                    if (s.Tile == null || s.Tile.IsFlipped || s.Tile.RemainingResource <= 0) continue;
                    if (s.Tile.OwnerPlayerId != consumer.PlayerId) continue;
                    var ind = config.GetIndustryLevel(s.Tile.IndustryId, s.Tile.Level);
                    if (ind != null && ind.ProducesResource == ResourceType.Beer)
                    {
                        chosen = s;
                        break;
                    }
                }

                // 2. Otherwise connected opponent brewery
                if (chosen == null)
                {
                    for (int i = 0; i < state.Slots.Count; i++)
                    {
                        var s = state.Slots[i];
                        if (s.Tile == null || s.Tile.IsFlipped || s.Tile.RemainingResource <= 0) continue;
                        if (!reachable.Contains(s.NodeId)) continue;
                        var ind = config.GetIndustryLevel(s.Tile.IndustryId, s.Tile.Level);
                        if (ind != null && ind.ProducesResource == ResourceType.Beer)
                        {
                            chosen = s;
                            break;
                        }
                    }
                }

                if (chosen == null)
                    return "No Beer available (build a Brewery or connect to one).";

                chosen.Tile.RemainingResource--;
                if (chosen.Tile.RemainingResource == 0)
                    FlipTile(state, config, chosen.Tile);
            }
            return null;
        }

        private static void FlipTile(GameState state, GameConfig config, PlacedTile tile)
        {
            if (tile.IsFlipped) return;
            tile.IsFlipped = true;
            var indCfg = config.GetIndustryLevel(tile.IndustryId, tile.Level);
            var owner = state.GetPlayer(tile.OwnerPlayerId);
            if (indCfg != null && owner != null)
            {
                owner.IncomeIndex = IncomeTrack.Advance(owner.IncomeIndex, indCfg.IncomeSteps);
                state.ActionLog.Add($"{owner.Name}'s {indCfg.DisplayName} (L{indCfg.Level}) flipped! (+{indCfg.IncomeSteps} income steps)");
            }
        }

        private static bool TrySpendMoney(PlayerState player, int amount)
        {
            if (amount <= 0) return true;
            if (player.Money < amount) return false;
            player.Money -= amount;
            player.SpentThisRound += amount;
            return true;
        }

        private static Card RemoveCardFromHand(PlayerState player, string cardId)
        {
            for (int i = 0; i < player.Hand.Count; i++)
            {
                if (player.Hand[i].CardId == cardId)
                {
                    var card = player.Hand[i];
                    player.Hand.RemoveAt(i);
                    return card;
                }
            }
            return null;
        }

        private static void AdvanceTurnOrRound(GameState state, GameConfig config)
        {
            state.ActionsRemainingThisTurn--;
            if (state.ActionsRemainingThisTurn > 0 && state.GetPlayer(state.CurrentPlayerId).Hand.Count > 0)
                return;

            state.CurrentTurnOrderIndex++;
            if (state.CurrentTurnOrderIndex < state.TurnOrder.Count)
            {
                state.ActionsRemainingThisTurn = (state.Era == Era.Canal && state.Round == 1)
                    ? config.FirstRoundActionsPerTurn
                    : config.MaxActionsPerTurn;
                return;
            }

            // End of Round
            // 1. Reorder TurnOrder by SpentThisRound ascending (stable sort)
            var indexed = new List<(int playerId, int spent, int prevOrder)>();
            for (int i = 0; i < state.TurnOrder.Count; i++)
            {
                int pid = state.TurnOrder[i];
                indexed.Add((pid, state.GetPlayer(pid).SpentThisRound, i));
            }
            indexed.Sort((a, b) =>
            {
                int cmp = a.spent.CompareTo(b.spent);
                return cmp != 0 ? cmp : a.prevOrder.CompareTo(b.prevOrder);
            });
            state.TurnOrder.Clear();
            var spentParts = new List<string>();
            var orderParts = new List<string>();
            for (int i = 0; i < state.Players.Count; i++)
            {
                spentParts.Add($"{state.Players[i].Name}: £{state.Players[i].SpentThisRound}");
            }
            for (int i = 0; i < indexed.Count; i++)
            {
                state.TurnOrder.Add(indexed[i].playerId);
                orderParts.Add(state.GetPlayer(indexed[i].playerId).Name);
            }
            state.ActionLog.Add($"Round {state.Round} end — Spent: {string.Join(", ", spentParts)} | New turn order: {string.Join(" -> ", orderParts)}");

            // 2. Reset spent & collect income
            for (int i = 0; i < state.Players.Count; i++)
            {
                var p = state.Players[i];
                p.SpentThisRound = 0;
                int income = IncomeTrack.GetIncomeValue(p.IncomeIndex);
                p.Money = Math.Max(0, p.Money + income);
            }

            // 3. Draw cards up to HandSize
            for (int i = 0; i < state.TurnOrder.Count; i++)
            {
                var p = state.GetPlayer(state.TurnOrder[i]);
                while (p.Hand.Count < config.HandSize && state.DrawDeck.Count > 0)
                {
                    int last = state.DrawDeck.Count - 1;
                    p.Hand.Add(state.DrawDeck[last]);
                    state.DrawDeck.RemoveAt(last);
                }
            }

            // 4. Check End of Era (deck empty and all hands empty)
            bool allHandsEmpty = true;
            for (int i = 0; i < state.Players.Count; i++)
            {
                if (state.Players[i].Hand.Count > 0)
                {
                    allHandsEmpty = false;
                    break;
                }
            }

            if (state.DrawDeck.Count == 0 && allHandsEmpty)
            {
                ScoreEra(state, config);
                if (state.Era == Era.Canal)
                {
                    TransitionToRailEra(state, config);
                }
                else
                {
                    state.Phase = GamePhase.GameOver;
                    state.ActionLog.Add("Rail Era complete! Game Over.");
                }
                return;
            }

            state.Round++;
            state.CurrentTurnOrderIndex = 0;
            state.ActionsRemainingThisTurn = config.MaxActionsPerTurn;
            state.ActionLog.Add($"--- {state.Era} Era, Round {state.Round} ---");
        }

        private static void ScoreEra(GameState state, GameConfig config)
        {
            // Score built links
            for (int i = 0; i < state.Links.Count; i++)
            {
                var link = state.Links[i];
                if (!link.IsBuilt) continue;
                var linkCfg = config.GetLink(link.LinkId);
                var owner = state.GetPlayer(link.OwnerPlayerId);
                if (linkCfg != null && owner != null)
                {
                    owner.VictoryPoints += NetworkGraph.CalculateLinkVictoryPoints(state, config, linkCfg);
                }
            }

            // Score flipped industry tiles
            for (int i = 0; i < state.Slots.Count; i++)
            {
                var tile = state.Slots[i].Tile;
                if (tile == null || !tile.IsFlipped) continue;
                var indCfg = config.GetIndustryLevel(tile.IndustryId, tile.Level);
                var owner = state.GetPlayer(tile.OwnerPlayerId);
                if (indCfg != null && owner != null)
                {
                    owner.VictoryPoints += indCfg.VictoryPoints;
                }
            }
            state.ActionLog.Add($"{state.Era} Era scored!");
        }

        private static void TransitionToRailEra(GameState state, GameConfig config)
        {
            // Remove all Canal links
            for (int i = 0; i < state.Links.Count; i++)
            {
                if (state.Links[i].IsBuilt && state.Links[i].EraBuilt == Era.Canal)
                {
                    state.Links[i].IsBuilt = false;
                    state.Links[i].OwnerPlayerId = -1;
                }
            }

            // Remove all Level 1 tiles
            for (int i = 0; i < state.Slots.Count; i++)
            {
                if (state.Slots[i].Tile != null && state.Slots[i].Tile.Level == 1)
                {
                    state.Slots[i].Tile = null;
                }
            }

            // Clear player discards & rebuild deck
            for (int i = 0; i < state.Players.Count; i++)
            {
                state.Players[i].Discard.Clear();
            }

            state.Era = Era.Rail;
            state.Round = 1;
            state.CurrentTurnOrderIndex = 0;
            state.ActionsRemainingThisTurn = config.MaxActionsPerTurn;
            BuildAndDealDeck(state, config);
            state.ActionLog.Add("=== Transitioned to Rail Era, Round 1 ===");
        }

        private static void BuildAndDealDeck(GameState state, GameConfig config)
        {
            state.DrawDeck.Clear();
            int seq = 1;
            for (int i = 0; i < config.Deck.Count; i++)
            {
                var dc = config.Deck[i];
                for (int c = 0; c < dc.Count; c++)
                {
                    state.DrawDeck.Add(new Card
                    {
                        CardId = $"card_{state.Era}_{seq++}",
                        Kind = dc.Kind,
                        TargetId = dc.TargetId
                    });
                }
            }

            // Deterministic Fisher-Yates shuffle
            var rng = new Random(state.RngState);
            for (int i = state.DrawDeck.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tmp = state.DrawDeck[i];
                state.DrawDeck[i] = state.DrawDeck[j];
                state.DrawDeck[j] = tmp;
            }
            state.RngState = rng.Next();

            for (int p = 0; p < state.Players.Count; p++)
            {
                var player = state.Players[p];
                while (player.Hand.Count < config.HandSize && state.DrawDeck.Count > 0)
                {
                    int last = state.DrawDeck.Count - 1;
                    player.Hand.Add(state.DrawDeck[last]);
                    state.DrawDeck.RemoveAt(last);
                }
            }
        }
    }
}
