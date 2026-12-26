using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Dominara.Models
{
    // Represents a country stored in the MongoDB Countries collection.
    public class Country
    {
        // Maps this property to MongoDB's document ID (_id).
        [BsonId]
        [BsonRepresentation(BsonType.String)]
        public string Id { get; set; } = string.Empty;

        // Stores the official name of the country.
        [BsonElement("countryName")]
        public string CountryName { get; set; } = string.Empty;

        // Stores the country's population.
        [BsonElement("population")]
        public long Population { get; set; }

        // Stores the year associated with the population estimate.
        [BsonElement("populationYear")]
        public int PopulationYear { get; set; }

        // Stores the source URL used for the population information.
        [BsonElement("populationSource")]
        public string PopulationSource { get; set; } = string.Empty;

        // Indicates whether the country is available for new games.
        [BsonElement("active")]
        public bool Active { get; set; }
    }
}
