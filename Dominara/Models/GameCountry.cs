using MongoDB.Bson.Serialization.Attributes;

namespace Dominara.Models
{
    public class GameCountry
    {

        // Identifies the original country in the master Countries collection.
        [BsonElement("countryId")]
        public string CountryId { get; set; } = string.Empty;

        // Stores a snapshot of the country's name when the game is created.
        [BsonElement("countryName")]
        public string CountryName { get; set; } = string.Empty;

        // Stores the population used when the game was created.
        [BsonElement("population")]
        public long Population { get; set; }

        // Records the year of the population data used.
        [BsonElement("populationYear")]
        public int PopulationYear { get; set; }

        // Records the original number of soldiers assigned to the country.
        [BsonElement("initialSoldiers")]
        public int InitialSoldiers { get; set; }

        // Tracks the country's current number of soldiers during gameplay.
        [BsonElement("soldiers")]
        public int Soldiers { get; set; }

        // Identifies the player or NPC who currently owns the country.
        [BsonElement("ownerPlayerId")]
        public string OwnerPlayerId { get; set; } = string.Empty;


    }
}
