using System;
using System.Collections.Generic;

namespace BrassEngine.Core
{
    [Serializable]
    public class Card
    {
        public string CardId;
        public CardKind Kind;
        public string TargetId;

        public Card Clone()
        {
            return new Card
            {
                CardId = CardId,
                Kind = Kind,
                TargetId = TargetId
            };
        }
    }

    [Serializable]
    public class PlacedTile
    {
        public string TileId;
        public int OwnerPlayerId;
        public string IndustryId;
        public int Level;
        public bool IsFlipped;
        public int RemainingResource;

        public PlacedTile Clone()
        {
            return new PlacedTile
            {
                TileId = TileId,
                OwnerPlayerId = OwnerPlayerId,
                IndustryId = IndustryId,
                Level = Level,
                IsFlipped = IsFlipped,
                RemainingResource = RemainingResource
            };
        }
    }

    [Serializable]
    public class SlotState
    {
        public string SlotId;
        public string NodeId;
        public PlacedTile Tile;

        /// <summary>
        /// Safe check after Unity JsonUtility deserialization (which turns null [Serializable] fields into empty objects).
        /// </summary>
        public bool HasTile => Tile != null && !string.IsNullOrEmpty(Tile.TileId) && Tile.Level > 0;

        public SlotState Clone()
        {
            return new SlotState
            {
                SlotId = SlotId,
                NodeId = NodeId,
                Tile = HasTile ? Tile.Clone() : null
            };
        }
    }

    [Serializable]
    public class LinkState
    {
        public string LinkId;
        public bool IsBuilt;
        public int OwnerPlayerId;
        public Era EraBuilt;

        public LinkState Clone()
        {
            return new LinkState
            {
                LinkId = LinkId,
                IsBuilt = IsBuilt,
                OwnerPlayerId = OwnerPlayerId,
                EraBuilt = EraBuilt
            };
        }
    }

    [Serializable]
    public class MerchantTileState
    {
        public string TileId;
        public string NodeId;
        public List<string> AcceptedIndustries = new List<string>();

        public bool IsEmpty => AcceptedIndustries == null || AcceptedIndustries.Count == 0;

        public MerchantTileState Clone()
        {
            return new MerchantTileState
            {
                TileId = TileId,
                NodeId = NodeId,
                AcceptedIndustries = new List<string>(AcceptedIndustries)
            };
        }
    }

    [Serializable]
    public class MerchantPortState
    {
        public string NodeId;
        public int BeerCount;
        public MerchantRewardType RewardType;
        public int RewardAmount;

        public MerchantPortState Clone()
        {
            return new MerchantPortState
            {
                NodeId = NodeId,
                BeerCount = BeerCount,
                RewardType = RewardType,
                RewardAmount = RewardAmount
            };
        }
    }

    [Serializable]
    public class PlayerIndustryStack
    {
        public string IndustryId;
        public List<int> RemainingLevels = new List<int>();

        public PlayerIndustryStack Clone()
        {
            return new PlayerIndustryStack
            {
                IndustryId = IndustryId,
                RemainingLevels = new List<int>(RemainingLevels)
            };
        }
    }

    [Serializable]
    public class PlayerState
    {
        public int PlayerId;
        public string Name;
        public string ColorHex;
        public int Money;
        public int IncomeIndex;
        public int VictoryPoints;
        public int SpentThisRound;
        public int LoansTaken;
        public List<Card> Hand = new List<Card>();
        public List<Card> Discard = new List<Card>();
        public List<PlayerIndustryStack> IndustryStacks = new List<PlayerIndustryStack>();

        public PlayerIndustryStack GetStack(string industryId)
        {
            for (int i = 0; i < IndustryStacks.Count; i++)
            {
                if (IndustryStacks[i].IndustryId == industryId)
                    return IndustryStacks[i];
            }
            return null;
        }

        public PlayerState Clone()
        {
            var copy = new PlayerState
            {
                PlayerId = PlayerId,
                Name = Name,
                ColorHex = ColorHex,
                Money = Money,
                IncomeIndex = IncomeIndex,
                VictoryPoints = VictoryPoints,
                SpentThisRound = SpentThisRound,
                LoansTaken = LoansTaken
            };
            for (int i = 0; i < Hand.Count; i++) copy.Hand.Add(Hand[i].Clone());
            for (int i = 0; i < Discard.Count; i++) copy.Discard.Add(Discard[i].Clone());
            for (int i = 0; i < IndustryStacks.Count; i++) copy.IndustryStacks.Add(IndustryStacks[i].Clone());
            return copy;
        }
    }

    [Serializable]
    public class GameState
    {
        public string ConfigId;
        public GamePhase Phase = GamePhase.Lobby;
        public Era Era = Era.Canal;
        public int Round = 1;
        public int CurrentTurnOrderIndex;
        public int ActionsRemainingThisTurn = 1;
        public List<int> TurnOrder = new List<int>();
        public List<Card> DrawDeck = new List<Card>();
        public int MarketCoal;
        public int MarketIron;
        public List<SlotState> Slots = new List<SlotState>();
        public List<LinkState> Links = new List<LinkState>();
        public List<MerchantPortState> MerchantPorts = new List<MerchantPortState>();
        public List<MerchantTileState> MerchantTiles = new List<MerchantTileState>();
        public List<PlayerState> Players = new List<PlayerState>();
        public List<string> ActionLog = new List<string>();
        public int NextTileSequence = 1;
        public int RngState;

        public int CurrentPlayerId
        {
            get
            {
                if (TurnOrder.Count == 0 || CurrentTurnOrderIndex < 0 || CurrentTurnOrderIndex >= TurnOrder.Count)
                    return -1;
                return TurnOrder[CurrentTurnOrderIndex];
            }
        }

        public PlayerState GetPlayer(int playerId)
        {
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].PlayerId == playerId) return Players[i];
            }
            return null;
        }

        public SlotState GetSlot(string slotId)
        {
            for (int i = 0; i < Slots.Count; i++)
            {
                if (Slots[i].SlotId == slotId) return Slots[i];
            }
            return null;
        }

        public LinkState GetLinkState(string linkId)
        {
            for (int i = 0; i < Links.Count; i++)
            {
                if (Links[i].LinkId == linkId) return Links[i];
            }
            return null;
        }

        public GameState Clone()
        {
            var copy = new GameState
            {
                ConfigId = ConfigId,
                Phase = Phase,
                Era = Era,
                Round = Round,
                CurrentTurnOrderIndex = CurrentTurnOrderIndex,
                ActionsRemainingThisTurn = ActionsRemainingThisTurn,
                TurnOrder = new List<int>(TurnOrder),
                MarketCoal = MarketCoal,
                MarketIron = MarketIron,
                ActionLog = new List<string>(ActionLog),
                NextTileSequence = NextTileSequence,
                RngState = RngState
            };
            for (int i = 0; i < DrawDeck.Count; i++) copy.DrawDeck.Add(DrawDeck[i].Clone());
            for (int i = 0; i < Slots.Count; i++) copy.Slots.Add(Slots[i].Clone());
            for (int i = 0; i < Links.Count; i++) copy.Links.Add(Links[i].Clone());
            for (int i = 0; i < MerchantPorts.Count; i++) copy.MerchantPorts.Add(MerchantPorts[i].Clone());
            for (int i = 0; i < MerchantTiles.Count; i++) copy.MerchantTiles.Add(MerchantTiles[i].Clone());
            for (int i = 0; i < Players.Count; i++) copy.Players.Add(Players[i].Clone());
            return copy;
        }
    }
}
