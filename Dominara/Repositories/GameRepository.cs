using Dominara.Data;
using Dominara.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Dominara.Repositories
{
    public class GameRepository
    {

        // Provides access to the Games collection in MongoDB.
        private readonly IMongoCollection<Game> _games;

        public GameRepository(MongoDbContext mongoDbContext)
        {
            // Connects this repository to the Games collection.
            _games = mongoDbContext.Database
                .GetCollection<Game>("Games");
        }

        // Saves a newly created game in MongoDB.
        public async Task CreateAsync(Game game)
        {
            await _games.InsertOneAsync(game);
        }

        // Updates an existing game document in MongoDB.
        public async Task<bool> UpdateAsync(Game game)
        {
            // Identify the game document that must be updated.
            var filter = Builders<Game>.Filter.Eq(
                existingGame => existingGame.Id, game.Id);

            // Replace the stored document with the updated game object.
            var result = await _games.ReplaceOneAsync(filter, game);

            // Return true if MongoDB found and updated the game.
            return result.MatchedCount > 0;
        }

        // Retrieves a game using its unique MongoDB ID.
        public async Task<Game?> GetByIdAsync(ObjectId gameId)
        {
            var filter = Builders<Game>.Filter.Eq(
                game => game.Id, gameId);

            return await _games.Find(filter).FirstOrDefaultAsync();
        }

        // Retrieves all games created by a particular registered user.
        public async Task<List<Game>> GetByUserAsync(string userId)
        {
            var filter = Builders<Game>.Filter.Eq(
                game => game.CreatedBy, userId);

            // Displays the most recently updated games first.
            return await _games
                .Find(filter)
                .SortByDescending(game => game.UpdatedAt)
                .ToListAsync();
        }

    }
}
