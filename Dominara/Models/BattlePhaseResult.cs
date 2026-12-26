namespace Dominara.Models
{
    public class BattlePhaseResult
    {
        // Stores the dice rolled by the attacking country.
        public List<int> AttackerDice { get; set; } = new();

        // Stores the dice rolled by the defending country.
        public List<int> DefenderDice { get; set; } = new();

        // Records how many attacking soldiers were lost in this phase.
        public int AttackerLosses { get; set; }

        // Records how many defending soldiers were lost in this phase.
        public int DefenderLosses { get; set; }

        // Identifies the country that initiated the attack.
        public string AttackingCountryId { get; set; } = string.Empty;

        // Identifies the country that was defending.
        public string DefendingCountryId { get; set; } = string.Empty;

        // Indicates whether the attack has ended after this phase.
        public bool IsAttackOver { get; set; }

        // Explains why the attack ended, or whether it is continuing.
        public BattleOutcome Outcome { get; set; }
    }
}
