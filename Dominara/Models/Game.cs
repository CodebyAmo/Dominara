using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Dominara.Models
{
    public class Game
    {
        // MongoDB automatically generates a unique ID for each game.
        [BsonId]
        public ObjectId Id { get; set; }

        // Identifies the registered user who created the game.
        [BsonElement("createdBy")]
        public string CreatedBy { get; set; } = string.Empty;

        // Tracks the current status of the game.
        // Store the enum as readable text in MongoDB.
        [BsonElement("status")]
        [BsonRepresentation(BsonType.String)]
        public GameStatus Status { get; set; }

        // Records the current round number.
        [BsonElement("roundNumber")]
        public int RoundNumber { get; set; } = 1;

        // Identifies the current participant using their position
        // in the Players list.
        [BsonElement("currentTurnIndex")]
        public int CurrentTurnIndex { get; set; }

        // Contains the human player and the nine NPC participants.
        [BsonElement("players")]
        public List<GamePlayer> Players { get; set; } = new();

        // Contains the ten countries selected for this game,
        // including their current soldiers and owners.
        [BsonElement("countries")]
        public List<GameCountry> Countries { get; set; } = new();

        // Identifies the winner when the game is completed.
        // This remains null while there is no winner.
        [BsonElement("winnerPlayerId")]
        [BsonIgnoreIfNull]
        public string? WinnerPlayerId { get; set; }

        // Records when the game was created.
        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Records when the game was last updated.
        [BsonElement("updatedAt")]
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
        //states whether an attack is currently in progress in the game.
        [BsonElement("isAttackInProgress")]
        public bool IsAttackInProgress { get; set; } = false;

        // Stores the ID of the participant who initiated the active attack.
        [BsonElement("activeAttackerPlayerId")]
        [BsonIgnoreIfNull]
        public string? ActiveAttackerPlayerId { get; set; }

        // Stores the ID of the country launching the attack.
        [BsonElement("activeAttackingCountryId")]
        [BsonIgnoreIfNull]
        public string? ActiveAttackingCountryId { get; set; }

        // Stores the ID of the country being attacked.
        [BsonElement("activeDefendingCountryId")]
        [BsonIgnoreIfNull]
        public string? ActiveDefendingCountryId { get; set; }

        // Records how many battle phases have been resolved
        // during the current attack.
        [BsonElement("activeBattlePhaseNumber")]
        public int ActiveBattlePhaseNumber { get; set; } = 0;
    }
}
