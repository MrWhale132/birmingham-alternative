using System;

namespace BrassEngine.Core
{
    [Serializable]
    public enum Era
    {
        Canal = 0,
        Rail = 1
    }

    [Serializable]
    public enum LinkEraMask
    {
        CanalOnly = 1,
        RailOnly = 2,
        Both = 3
    }

    [Serializable]
    public enum ResourceType
    {
        None = 0,
        Coal = 1,
        Iron = 2,
        Beer = 3
    }

    [Serializable]
    public enum CardKind
    {
        Location = 0,
        Industry = 1,
        WildLocation = 2,
        WildIndustry = 3
    }

    [Serializable]
    public enum ActionType
    {
        Build = 0,
        Network = 1,
        Develop = 2,
        Sell = 3,
        Loan = 4,
        Scout = 5,
        Pass = 6
    }

    [Serializable]
    public enum GamePhase
    {
        Lobby = 0,
        Playing = 1,
        GameOver = 2
    }

    [Serializable]
    public enum MerchantRewardType
    {
        None = 0,
        Money = 1,
        VictoryPoints = 2,
        IncomeSteps = 3,
        FreeDevelop = 4
    }
}
