using Dominara.Data;
using Dominara.Models;
using MongoDB.Driver;

namespace Dominara.Repositories
{
    public class CountryRepository
    {
        // Represents the Countries collection in MongoDB.
        private readonly IMongoCollection<Country> _countries;

        // Constructor: receives the MongoDB context through dependency injection.
        public CountryRepository(MongoDbContext mongoDbContext)
        {
            // Connects this repository to the Countries collection.
            _countries = mongoDbContext.Database
                .GetCollection<Country>("Countries");
        }

        // Retrieves all active countries from the database.
        public async Task<List<Country>> GetActiveCountriesAsync()
        {
            // Filter the collection to include only active countries.
            var filter = Builders<Country>.Filter.Eq(
                country => country.Active, true);

            // Execute the query and return the matching countries.
            return await _countries.Find(filter).ToListAsync();
        }

    }
}
