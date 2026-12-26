using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Dominara.Models
{
    public class GameEvent
    {

        // Provides a unique identifier for each recorded event.
        [BsonId]
        public ObjectId Id { get; set; }

        // Identifies the game to which this event belongs.
        [BsonElement("gameId")]
        public ObjectId GameId { get; set; }

        // Records the event's position in the game's history.
        [BsonElement("sequenceNumber")]
        public int SequenceNumber { get; set; }

        // Identifies the category of the recorded event.
        // Store the enum as readable text in MongoDB.
        [BsonElement("eventType")]
        [BsonRepresentation(BsonType.String)]
        public GameEventType EventType { get; set; }

        // Records the round in which the event occurred.
        [BsonElement("roundNumber")]
        public int RoundNumber { get; set; }

        // Identifies the player or NPC responsible for the event.
        // Some events, such as game creation, may not have an actor.
        [BsonElement("actorPlayerId")]
        [BsonIgnoreIfNull]
        public string? ActorPlayerId { get; set; }

        // Provides a human-readable explanation of the event.
        [BsonElement("description")]
        public string Description { get; set; } = string.Empty;

        // Stores additional structured information, such as dice rolls
        // and soldier losses.
        [BsonElement("details")]
        public BsonDocument Details { get; set; } = new BsonDocument();

        // Records when the event occurred.
        [BsonElement("createdAt")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    }
}
