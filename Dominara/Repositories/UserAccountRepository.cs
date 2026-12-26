
using Dominara.Data;
using Dominara.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Dominara.Repositories
{
    // Handles MongoDB operations for registered Dominara players.
    public class UserAccountRepository
    {
        private readonly IMongoCollection<UserAccount> _users;

        // Ensures the database index is created only once
        // per application instance, even during concurrent requests.
        private readonly Lazy<Task> _indexInitialization;

        public UserAccountRepository(MongoDbContext mongoDbContext)
        {
            ArgumentNullException.ThrowIfNull(mongoDbContext);

            // Use a separate collection for player accounts.
            _users = mongoDbContext.Database
                .GetCollection<UserAccount>("UserAccounts");

            // Delay index creation until the first account operation.
            _indexInitialization = new Lazy<Task>(
                CreateIndexesAsync);
        }

        // Creates a unique index to prevent two accounts
        // from registering with the same normalized email.
        private async Task CreateIndexesAsync()
        {
            var indexKeys = Builders<UserAccount>.IndexKeys
                .Ascending(user => user.NormalizedEmail);

            var indexOptions = new CreateIndexOptions
            {
                Name = "unique_normalized_email",
                Unique = true
            };

            var indexModel = new CreateIndexModel<UserAccount>(
                indexKeys,
                indexOptions);

            await _users.Indexes.CreateOneAsync(indexModel);
        }

        // Finds an account by its normalized email address.
        // Returns null when the email is not registered.
        public async Task<UserAccount?> GetByNormalizedEmailAsync(
            string normalizedEmail)
        {
            if (string.IsNullOrWhiteSpace(normalizedEmail))
            {
                throw new ArgumentException(
                    "A normalized email address is required.",
                    nameof(normalizedEmail));
            }

            await _indexInitialization.Value;

            var filter = Builders<UserAccount>.Filter.Eq(
                user => user.NormalizedEmail,
                normalizedEmail);

            return await _users
                .Find(filter)
                .FirstOrDefaultAsync();
        }

        // Finds a registered player using their MongoDB ID.
        public async Task<UserAccount?> GetByIdAsync(ObjectId userId)
        {
            await _indexInitialization.Value;

            var filter = Builders<UserAccount>.Filter.Eq(
                user => user.Id,
                userId);

            return await _users
                .Find(filter)
                .FirstOrDefaultAsync();
        }

        // Saves a newly registered player to MongoDB.
        public async Task CreateAsync(UserAccount user)
        {
            ArgumentNullException.ThrowIfNull(user);

            if (string.IsNullOrWhiteSpace(user.NormalizedEmail))
            {
                throw new ArgumentException(
                    "The user's normalized email is required.",
                    nameof(user));
            }

            if (string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                throw new ArgumentException(
                    "A password hash is required.",
                    nameof(user));
            }

            await _indexInitialization.Value;

            // MongoDB's unique index will reject duplicate emails.
            await _users.InsertOneAsync(user);
        }
    }
}
