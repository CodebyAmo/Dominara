namespace Dominara.Models
{
    // Defines the types of events that can be recorded during a game.
    public enum GameEventType
    {
        GameCreated,
        GameStarted,
        TurnAdvanced,
        RoundStarted,
        AttackDeclared,
        BattleResolved,
        CountryConquered,
        SoldiersTransferred,
        ReinforcementsAwarded,
        ReinforcementsAllocated,
        PlayerEliminated,
        NpcDecisionMade,
        GameCompleted
    }
}
