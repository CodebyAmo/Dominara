using MongoDB.Bson.Serialization.Attributes;

namespace Dominara.Models
{
    public class GamePlayer
    {
        // Identifies this participant within the game.
        [BsonElement("id")]
        public string Id { get; set; } = string.Empty;

        // Stores the participant's display name.
        [BsonElement("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        // Identifies whether the participant is human or computer-controlled.
        [BsonElement("type")]
        public PlayerType Type { get; set; }

        // Links a human participant to their registered account.
        // NPCs do not need a registered user account.
        [BsonElement("userId")]
        [BsonIgnoreIfNull]
        public string? UserId { get; set; }

        // Indicates whether the participant has lost all their countries.
        [BsonElement("isEliminated")]
        public bool IsEliminated { get; set; }

        // Determines the participant's position in the turn order.
        [BsonElement("turnOrder")]
        public int TurnOrder { get; set; }

        // Tracks whether the participant has already used their one attack for the current turn.
        [BsonElement("hasAttackedThisTurn")]
        public bool HasAttackedThisTurn { get; set; } = false;

        // Stores the number of reinforcements the participant
        // still needs to allocate during their current turn.
        [BsonElement("pendingReinforcements")]
        public int PendingReinforcements { get; set; } = 0;

        // Records the last round in which the participant
        // received reinforcements. This prevents duplicate awards.
        [BsonElement("lastReinforcementRound")]
        public int LastReinforcementRound { get; set; } = 0;

    }
}
