using System;
using System.Collections.Generic;

namespace BrassEngine.Core
{
    [Serializable]
    public class PublicPlayerSummary
    {
        public int PlayerId;
        public string Name;
        public string ColorHex;
        public int Money;
        public int IncomeIndex;
        public int VictoryPoints;
        public int SpentThisRound;
        public int LoansTaken;
        public int HandCount;
        public int DiscardCount;
        public List<PlayerIndustryStack> IndustryStacks = new List<PlayerIndustryStack>();
    }

    /// <summary>
    /// Sanitized state sent by the Host to a specific Client so opponents' hands and the draw deck stay hidden.
    /// </summary>
    [Serializable]
    public class PlayerViewState
    {
        public int ViewerPlayerId;
        public string ConfigId;
        public GamePhase Phase;
        public Era Era;
        public int Round;
        public int CurrentPlayerId;
        public int ActionsRemainingThisTurn;
        public List<int> TurnOrder = new List<int>();
        public int DrawDeckCount;
        public int MarketCoal;
        public int MarketIron;
        public List<SlotState> Slots = new List<SlotState>();
        public List<LinkState> Links = new List<LinkState>();
        public List<MerchantPortState> MerchantPorts = new List<MerchantPortState>();
        public List<MerchantTileState> MerchantTiles = new List<MerchantTileState>();
        public List<PublicPlayerSummary> Players = new List<PublicPlayerSummary>();
        public List<Card> MyHand = new List<Card>();
        public List<string> ActionLog = new List<string>();

        public static PlayerViewState FromGameState(GameState state, int viewerPlayerId)
        {
            var view = new PlayerViewState
            {
                ViewerPlayerId = viewerPlayerId,
                ConfigId = state.ConfigId,
                Phase = state.Phase,
                Era = state.Era,
                Round = state.Round,
                CurrentPlayerId = state.CurrentPlayerId,
                ActionsRemainingThisTurn = state.ActionsRemainingThisTurn,
                TurnOrder = new List<int>(state.TurnOrder),
                DrawDeckCount = state.DrawDeck.Count,
                MarketCoal = state.MarketCoal,
                MarketIron = state.MarketIron,
                ActionLog = new List<string>(state.ActionLog)
            };

            for (int i = 0; i < state.Slots.Count; i++) view.Slots.Add(state.Slots[i].Clone());
            for (int i = 0; i < state.Links.Count; i++) view.Links.Add(state.Links[i].Clone());
            for (int i = 0; i < state.MerchantPorts.Count; i++) view.MerchantPorts.Add(state.MerchantPorts[i].Clone());
            for (int i = 0; i < state.MerchantTiles.Count; i++) view.MerchantTiles.Add(state.MerchantTiles[i].Clone());

            for (int i = 0; i < state.Players.Count; i++)
            {
                var p = state.Players[i];
                var summary = new PublicPlayerSummary
                {
                    PlayerId = p.PlayerId,
                    Name = p.Name,
                    ColorHex = p.ColorHex,
                    Money = p.Money,
                    IncomeIndex = p.IncomeIndex,
                    VictoryPoints = p.VictoryPoints,
                    SpentThisRound = p.SpentThisRound,
                    LoansTaken = p.LoansTaken,
                    HandCount = p.Hand.Count,
                    DiscardCount = p.Discard.Count
                };
                for (int s = 0; s < p.IndustryStacks.Count; s++)
                    summary.IndustryStacks.Add(p.IndustryStacks[s].Clone());
                view.Players.Add(summary);

                if (p.PlayerId == viewerPlayerId)
                {
                    for (int h = 0; h < p.Hand.Count; h++)
                        view.MyHand.Add(p.Hand[h].Clone());
                }
            }

            return view;
        }
    }
}
