using System.Collections.Generic;

namespace BrassEngine.Core
{
    public static class NetworkGraph
    {
        public static HashSet<string> GetReachableNodes(GameState state, GameConfig config, string startNodeId)
        {
            var visited = new HashSet<string>();
            if (string.IsNullOrEmpty(startNodeId)) return visited;

            var queue = new Queue<string>();
            visited.Add(startNodeId);
            queue.Enqueue(startNodeId);

            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                for (int i = 0; i < state.Links.Count; i++)
                {
                    var linkState = state.Links[i];
                    if (!linkState.IsBuilt) continue;

                    var linkCfg = config.GetLink(linkState.LinkId);
                    if (linkCfg == null) continue;

                    string neighbor = null;
                    if (linkCfg.NodeA == current) neighbor = linkCfg.NodeB;
                    else if (linkCfg.NodeB == current) neighbor = linkCfg.NodeA;

                    if (neighbor != null && !visited.Contains(neighbor))
                    {
                        visited.Add(neighbor);
                        queue.Enqueue(neighbor);
                    }
                }
            }

            return visited;
        }

        public static Dictionary<string, int> GetNodeDistances(GameState state, GameConfig config, string startNodeId)
        {
            var distances = new Dictionary<string, int>();
            if (string.IsNullOrEmpty(startNodeId)) return distances;

            var queue = new Queue<string>();
            distances[startNodeId] = 0;
            queue.Enqueue(startNodeId);

            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                int dist = distances[current];

                for (int i = 0; i < state.Links.Count; i++)
                {
                    var linkState = state.Links[i];
                    if (!linkState.IsBuilt) continue;

                    var linkCfg = config.GetLink(linkState.LinkId);
                    if (linkCfg == null) continue;

                    string neighbor = null;
                    if (linkCfg.NodeA == current) neighbor = linkCfg.NodeB;
                    else if (linkCfg.NodeB == current) neighbor = linkCfg.NodeA;

                    if (neighbor != null && !distances.ContainsKey(neighbor))
                    {
                        distances[neighbor] = dist + 1;
                        queue.Enqueue(neighbor);
                    }
                }
            }

            return distances;
        }

        public static bool PlayerHasAnyBoardPresence(GameState state, int playerId)
        {
            for (int i = 0; i < state.Slots.Count; i++)
            {
                if (state.Slots[i].Tile != null && state.Slots[i].Tile.OwnerPlayerId == playerId)
                    return true;
            }
            for (int i = 0; i < state.Links.Count; i++)
            {
                if (state.Links[i].IsBuilt && state.Links[i].OwnerPlayerId == playerId)
                    return true;
            }
            return false;
        }

        public static bool IsInPlayerNetwork(GameState state, GameConfig config, int playerId, string nodeId)
        {
            for (int i = 0; i < state.Slots.Count; i++)
            {
                var slot = state.Slots[i];
                if (slot.NodeId == nodeId && slot.Tile != null && slot.Tile.OwnerPlayerId == playerId)
                    return true;
            }

            for (int i = 0; i < state.Links.Count; i++)
            {
                var linkState = state.Links[i];
                if (!linkState.IsBuilt || linkState.OwnerPlayerId != playerId) continue;

                var linkCfg = config.GetLink(linkState.LinkId);
                if (linkCfg != null && (linkCfg.NodeA == nodeId || linkCfg.NodeB == nodeId))
                    return true;
            }

            return false;
        }

        public static bool IsConnectedToMerchant(GameState state, GameConfig config, string startNodeId, string requiredIndustryId = null)
        {
            var reachable = GetReachableNodes(state, config, startNodeId);
            for (int i = 0; i < config.Nodes.Count; i++)
            {
                var node = config.Nodes[i];
                if (!node.IsMerchant || !reachable.Contains(node.NodeId)) continue;

                if (string.IsNullOrEmpty(requiredIndustryId))
                    return true;

                // Check MerchantTiles in state first (if configured), otherwise fallback to MerchantAcceptedIndustries
                bool hasMerchantTilesForNode = false;
                for (int m = 0; m < state.MerchantTiles.Count; m++)
                {
                    var mt = state.MerchantTiles[m];
                    if (mt.NodeId != node.NodeId) continue;
                    hasMerchantTilesForNode = true;
                    if (mt.AcceptedIndustries != null && mt.AcceptedIndustries.Contains(requiredIndustryId))
                        return true;
                }

                if (!hasMerchantTilesForNode && node.MerchantAcceptedIndustries.Contains(requiredIndustryId))
                    return true;
            }
            return false;
        }

        public static List<MerchantPortState> GetConnectedMerchantPortsAccepting(GameState state, GameConfig config, string startNodeId, string requiredIndustryId)
        {
            var result = new List<MerchantPortState>();
            var reachable = GetReachableNodes(state, config, startNodeId);
            for (int p = 0; p < state.MerchantPorts.Count; p++)
            {
                var port = state.MerchantPorts[p];
                if (!reachable.Contains(port.NodeId)) continue;

                bool accepts = false;
                for (int m = 0; m < state.MerchantTiles.Count; m++)
                {
                    var mt = state.MerchantTiles[m];
                    if (mt.NodeId == port.NodeId && mt.AcceptedIndustries != null && mt.AcceptedIndustries.Contains(requiredIndustryId))
                    {
                        accepts = true;
                        break;
                    }
                }
                if (accepts) result.Add(port);
            }
            return result;
        }

        public static int CalculateLinkVictoryPoints(GameState state, GameConfig config, MapLinkConfig linkCfg)
        {
            int vp = 0;
            vp += GetNodeLinkVp(state, config, linkCfg.NodeA);
            vp += GetNodeLinkVp(state, config, linkCfg.NodeB);
            return vp;
        }

        private static int GetNodeLinkVp(GameState state, GameConfig config, string nodeId)
        {
            var nodeCfg = config.GetNode(nodeId);
            if (nodeCfg == null) return 0;
            if (nodeCfg.IsMerchant) return nodeCfg.MerchantLinkVp;

            int vp = 0;
            for (int i = 0; i < state.Slots.Count; i++)
            {
                var slot = state.Slots[i];
                if (slot.NodeId == nodeId && slot.Tile != null && slot.Tile.IsFlipped)
                {
                    var indCfg = config.GetIndustryLevel(slot.Tile.IndustryId, slot.Tile.Level);
                    if (indCfg != null) vp += indCfg.LinkVictoryPoints;
                }
            }
            return vp;
        }
    }
}
