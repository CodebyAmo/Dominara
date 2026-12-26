
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Dominara.Models
{
    // Represents a registered Dominara player.
    // Each account will be stored in MongoDB.
    public class UserAccount
    {
        // MongoDB generates a unique identifier for each account.
        [BsonId]
        public ObjectId Id { get; set; }

        // The name displayed to other players in Dominara.
        [BsonElement("displayName")]
        public string DisplayName { get; set; } = string.Empty;

        // The player's email address, used when logging in.
        [BsonElement("email")]
        public string Email { get; set; } = string.Empty;

        // Stores a standardised version of the email address.
        // This will help us prevent duplicate registrations.
        [BsonElement("normalizedEmail")]
        public string NormalizedEmail { get; set; } = string.Empty;

        // Stores the password HASH, never the original password.
        // ASP.NET Core's PasswordHasher will create and verify it.
        [BsonElement("passwordHash")]
        public string PasswordHash { get; set; } = string.Empty;

        // Records when the player registered.
        [BsonElement("createdAtUtc")]
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    }
}
