using System;
using System.Collections.Generic;

namespace BrassEngine.Core
{
    [Serializable]
    public class PlayerAction
    {
        public ActionType Type;
        public string CardId;

        // Build
        public string SlotId;
        public string IndustryId;

        // Network
        public string LinkId;
        public string SecondLinkId; // Optional in Rail era

        // Develop
        public List<string> DevelopIndustryIds = new List<string>();

        // Sell
        public List<string> SellSlotIds = new List<string>();
        public string BeerSourceSlotId;     // Optional: specific Brewery slot on the map
        public string BeerSourcePortNodeId; // Optional: specific connected Merchant Port node

        // Scout
        public List<string> ScoutExtraDiscardCardIds = new List<string>();
    }

    [Serializable]
    public class ActionResult
    {
        public bool Success;
        public string Error;
        public GameState State;

        public static ActionResult Ok(GameState state)
        {
            return new ActionResult { Success = true, State = state };
        }

        public static ActionResult Fail(string error)
        {
            return new ActionResult { Success = false, Error = error };
        }
    }
}
