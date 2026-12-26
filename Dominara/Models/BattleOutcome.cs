namespace Dominara.Models
{
    // Describes the result of an attack after a battle phase.
    public enum BattleOutcome
    {
        // Both countries still have soldiers and the attack can continue.
        Ongoing,

        // The attacker has only one soldier remaining and cannot continue.
        AttackerStopped,

        // The defending country has lost all its soldiers.
        DefenderDefeated
    }
}
