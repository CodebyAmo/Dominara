using Dominara.Data;
using Dominara.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Dominara.Repositories
{
    public class GameEventRepository
    {
        // Provides access to the separate GameEvents collection.
        private readonly IMongoCollection<GameEvent> _gameEvents;

        public GameEventRepository(MongoDbContext mongoDbContext)
        {
            // Connects the repository to the GameEvents collection.
            _gameEvents = mongoDbContext.Database
                .GetCollection<GameEvent>("GameEvents");
        }

        // Saves a new event in the game's history.
        public async Task CreateAsync(GameEvent gameEvent)
        {
            await _gameEvents.InsertOneAsync(gameEvent);
        }

        // Retrieves all events belonging to a particular game,
        // displaying them in the order in which they occurred.
        public async Task<List<GameEvent>> GetByGameIdAsync(ObjectId gameId)
        {
            var filter = Builders<GameEvent>.Filter.Eq(
                gameEvent => gameEvent.GameId, gameId);

            return await _gameEvents
                .Find(filter)
                .SortBy(gameEvent => gameEvent.SequenceNumber)
                .ToListAsync();
        }

        // Retrieves the latest event recorded for a particular game.
        public async Task<GameEvent?> GetLatestAsync(ObjectId gameId)
        {
            var filter = Builders<GameEvent>.Filter.Eq(
                gameEvent => gameEvent.GameId, gameId);

            return await _gameEvents
                .Find(filter)
                .SortByDescending(gameEvent => gameEvent.SequenceNumber)
                .FirstOrDefaultAsync();
        }

    }
}
