using System.Text.Json.Serialization;

namespace Dominara.Models
{
    public class NpcTurnDecision
    {

        // Countries and soldier amounts chosen for reinforcement allocation.
        [JsonPropertyName("reinforcementAllocations")]
        public List<NpcSoldierAllocation> ReinforcementAllocations
        { get; set; } = new();

        // Explains why the NPC allocated reinforcements this way.
        [JsonPropertyName("reinforcementReason")]
        public string ReinforcementReason { get; set; } = string.Empty;

        // Soldier transfers between countries owned by the NPC.
        [JsonPropertyName("soldierTransfers")]
        public List<NpcSoldierTransfer> SoldierTransfers
        { get; set; } = new();

        // Explains the NPC's transfer decisions.
        [JsonPropertyName("transferReason")]
        public string TransferReason { get; set; } = string.Empty;

        // Determines whether the NPC wants to attack or skip.
        [JsonPropertyName("shouldAttack")]
        public bool ShouldAttack { get; set; }

        // The country the NPC will use to launch an attack.
        // Empty when the NPC decides to skip.
        [JsonPropertyName("attackingCountryId")]
        public string AttackingCountryId { get; set; } = string.Empty;

        // The enemy country selected as the attack target.
        // Empty when the NPC decides to skip.
        [JsonPropertyName("targetCountryId")]
        public string TargetCountryId { get; set; } = string.Empty;

        // Explains why the NPC chose to attack or skip.
        [JsonPropertyName("attackReason")]
        public string AttackReason { get; set; } = string.Empty;
    }

    // Represents a country's reinforcement allocation.
    public class NpcSoldierAllocation
    {
        [JsonPropertyName("countryId")]
        public string CountryId { get; set; } = string.Empty;

        [JsonPropertyName("soldiers")]
        public int Soldiers { get; set; }
    }

    // Represents a transfer of soldiers between two owned countries.
    public class NpcSoldierTransfer
    {
        [JsonPropertyName("fromCountryId")]
        public string FromCountryId { get; set; } = string.Empty;

        [JsonPropertyName("toCountryId")]
        public string ToCountryId { get; set; } = string.Empty;

        [JsonPropertyName("soldiers")]
        public int Soldiers { get; set; }
    }

    // Represents an NPC's decision during an ongoing attack.
    // Contains the AI's battle commentary and continuation decision.
    public class NpcAttackContinuationDecision
    {
        // Indicates whether the NPC wants to continue attacking.
        [JsonPropertyName("continueAttack")]
        public bool ContinueAttack { get; set; }

        // Explains why the NPC wants to continue or stop.
        [JsonPropertyName("explanation")]
        public string Explanation { get; set; } = string.Empty;

        // Describes the actual battle results.
        [JsonPropertyName("commentary")]
        public string Commentary { get; set; } = string.Empty;
    }
}
