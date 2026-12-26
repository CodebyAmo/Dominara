using Dominara.Models;
using Dominara.Repositories;
using MongoDB.Bson;

namespace Dominara.Services
{
    public class GameService
    {

        private readonly CountryRepository _countryRepository;
        private readonly GameRepository _gameRepository;
        private readonly GameEventRepository _gameEventRepository;
        private readonly SoldierCalculationService _soldierCalculationService;
        // Handles player turn order and round progression.
        private readonly TurnManager _turnManager;
        // Handles country ownership changes and conquest rewards.
        private readonly ConquestService _conquestService;

        // Checks player elimination and the game's victory condition.
        private readonly GameEndService _gameEndService;
        // Calculates and manages player reinforcement soldiers.
        private readonly ReinforcementService _reinforcementService;

        // Injects the repositories and service needed to create a game.
        public GameService(
            CountryRepository countryRepository,
            GameRepository gameRepository,
            GameEventRepository gameEventRepository,
            SoldierCalculationService soldierCalculationService, 
            ReinforcementService reinforcementService,
            TurnManager turnManager , 
            ConquestService conquestService,
            GameEndService gameEndService
            
            )
        {
            _countryRepository = countryRepository;
            _gameRepository = gameRepository;
            _gameEventRepository = gameEventRepository;
            _soldierCalculationService = soldierCalculationService;
            _turnManager = turnManager;
            _conquestService = conquestService;
            _gameEndService = gameEndService;
            _reinforcementService = reinforcementService;
        }

        // Creates a new game with one human player and nine NPCs.
        public async Task<Game> CreateGameAsync(
            string userId,
            string displayName,
            string selectedCountryId)
        {
            // Validate the information supplied by the player.
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException(
                    "A valid user ID is required.", nameof(userId));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException(
                    "A display name is required.", nameof(displayName));
            }

            if (string.IsNullOrWhiteSpace(selectedCountryId))
            {
                throw new ArgumentException(
                    "A starting country must be selected.",
                    nameof(selectedCountryId));
            }

            // Retrieve all active countries from MongoDB.
            var availableCountries =
                await _countryRepository.GetActiveCountriesAsync();

            // A game requires ten different countries.
            if (availableCountries.Count < 10)
            {
                throw new InvalidOperationException(
                    "At least ten active countries are required.");
            }

            // Find the country selected by the human player.
            var humanCountry = availableCountries.FirstOrDefault(
                country => country.Id == selectedCountryId);

            if (humanCountry == null)
            {
                throw new ArgumentException(
                    "The selected country is not available.",
                    nameof(selectedCountryId));
            }

            // Exclude the human player's country from NPC selection.
            var npcCountryOptions = availableCountries
                .Where(country => country.Id != selectedCountryId)
                .ToList();

            // Randomise the available countries before selecting nine.
            Shuffle(npcCountryOptions);

            var selectedNpcCountries = npcCountryOptions
                .Take(9)
                .ToList();

            // Create the human participant.
            var humanPlayer = new GamePlayer
            {
                Id = Guid.NewGuid().ToString("N"),
                DisplayName = displayName,
                Type = PlayerType.Human,
                UserId = userId,
                IsEliminated = false
            };

            var players = new List<GamePlayer>
            {
                humanPlayer
            };

            var gameCountries = new List<GameCountry>();

            // Assign the human player's selected country.
            gameCountries.Add(
                CreateGameCountry(humanCountry, humanPlayer.Id));

            // Create nine NPCs and assign each one a different country.
            for (int i = 0; i < selectedNpcCountries.Count; i++)
            {
                var npcPlayer = new GamePlayer
                {
                    Id = Guid.NewGuid().ToString("N"),
                    DisplayName = $"NPC {i + 1}",
                    Type = PlayerType.NPC,
                    UserId = null,
                    IsEliminated = false
                };

                players.Add(npcPlayer);

                gameCountries.Add(
                    CreateGameCountry(
                        selectedNpcCountries[i],
                        npcPlayer.Id));
            }

            // Randomise the order in which all ten participants play.
            Shuffle(players);

            // Assign each participant a unique position in the turn order.
            for (int i = 0; i < players.Count; i++)
            {
                players[i].TurnOrder = i + 1;
            }

            // Prepare the complete game document.
            var currentTime = DateTime.UtcNow;

            var game = new Game
            {
                CreatedBy = userId,
                Status = GameStatus.InProgress,
                RoundNumber = 1,
                CurrentTurnIndex = 0,
                Players = players,
                Countries = gameCountries,
                CreatedAt = currentTime,
                UpdatedAt = currentTime
            };

            // Save the game before recording events that reference its ID.
            await _gameRepository.CreateAsync(game);

            // Record that the game has been created.
            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = 1,
                EventType = GameEventType.GameCreated,
                RoundNumber = 1,
                ActorPlayerId = humanPlayer.Id,
                Description = $"{displayName} created a new game.",
                CreatedAt = currentTime
            });

            // Record that gameplay has started.
            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = 2,
                EventType = GameEventType.GameStarted,
                RoundNumber = 1,
                Description = "The game has started.",
                CreatedAt = currentTime
            });

            return game;
        }


        // Completes the current participant's turn and advances the game.
        public async Task<Game> AdvanceTurnAsync(
            ObjectId gameId,
            string actorPlayerId)
        {
            // Validate the information supplied to the method.
            if (string.IsNullOrWhiteSpace(actorPlayerId))
            {
                throw new ArgumentException(
                    "The participant ID is required.",
                    nameof(actorPlayerId));
            }

            // Retrieve the latest saved game from MongoDB.
            var game = await _gameRepository.GetByIdAsync(gameId);

            if (game == null)
            {
                throw new InvalidOperationException(
                    "The requested game could not be found.");
            }

            // Prevent turns from advancing after the game has ended.
            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "The game is no longer active.");
            }

            // A participant must finish or stop an active attack
            // before their turn can end.
            if (game.IsAttackInProgress)
            {
                throw new InvalidOperationException(
                    "You must finish or stop the active attack before ending your turn.");
            }

            // Identify the participant whose turn is currently active.
            var currentPlayer = _turnManager.GetCurrentPlayer(game);

            // Prevent a participant from advancing someone else's turn.
            if (!string.Equals(
                currentPlayer.Id,
                actorPlayerId,
                StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "It is not this participant's turn.");
            }

            // A participant must allocate their reinforcements
            // before they can finish their turn.
            if (currentPlayer.PendingReinforcements > 0)
            {
                throw new InvalidOperationException(
                    "You must allocate all pending reinforcements before ending your turn.");
            }

            // Remember the round before advancing.
            int previousRound = game.RoundNumber;

            // Find the next participant who has not been eliminated.
            var nextPlayer = _turnManager.MoveToNextPlayer(game);

            if (nextPlayer == null)
            {
                throw new InvalidOperationException(
                    "There is no next participant. Check whether the game has ended.");
            }

            // Calculate and award reinforcements when a participant's
            // turn begins in Round 2 or later.
            int reinforcementsAwarded = 0;

            if (game.RoundNumber >= 2 &&
                nextPlayer.LastReinforcementRound < game.RoundNumber)
            {
                reinforcementsAwarded =
                    _reinforcementService.CalculateReinforcements(
                        game,
                        nextPlayer.Id);

                // Store the award until the participant allocates it.
                nextPlayer.PendingReinforcements = reinforcementsAwarded;

                // Remember which round this participant received reinforcements.
                nextPlayer.LastReinforcementRound = game.RoundNumber;
            }

            // Save the updated game state in MongoDB.
            bool updated = await _gameRepository.UpdateAsync(game);

            if (!updated)
            {
                throw new InvalidOperationException(
                    "The game could not be updated in the database.");
            }

            // Retrieve the latest event to maintain consecutive event numbers.
            var latestEvent = await _gameEventRepository.GetLatestAsync(gameId);

            int nextSequenceNumber =
                latestEvent == null ? 1 : latestEvent.SequenceNumber + 1;

            // Record the completed turn and the next participant.
            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = nextSequenceNumber++,
                EventType = GameEventType.TurnAdvanced,
                RoundNumber = game.RoundNumber,
                ActorPlayerId = currentPlayer.Id,
                Description =
                    $"{currentPlayer.DisplayName} completed their turn. " +
                    $"It is now {nextPlayer.DisplayName}'s turn.",
                        Details = new BsonDocument
            {
                { "previousPlayerId", currentPlayer.Id },
                { "nextPlayerId", nextPlayer.Id }
            },
                CreatedAt = DateTime.UtcNow
            });

            // Record the start of a new round when applicable.
            if (game.RoundNumber > previousRound)
            {
                await _gameEventRepository.CreateAsync(new GameEvent
                {
                    GameId = game.Id,
                    SequenceNumber = nextSequenceNumber++,
                    EventType = GameEventType.RoundStarted,
                    RoundNumber = game.RoundNumber,
                    Description = $"Round {game.RoundNumber} has started.",
                    Details = new BsonDocument
                    {
                        { "roundNumber", game.RoundNumber }
                    },
                    CreatedAt = DateTime.UtcNow
                });
            }

            // Record the reinforcement award when one was issued.
            if (reinforcementsAwarded > 0)
            {
                await _gameEventRepository.CreateAsync(new GameEvent
                {
                    GameId = game.Id,
                    SequenceNumber = nextSequenceNumber++,
                    EventType = GameEventType.ReinforcementsAwarded,
                    RoundNumber = game.RoundNumber,
                    ActorPlayerId = nextPlayer.Id,
                    Description =
                        $"{nextPlayer.DisplayName} received " +
                        $"{reinforcementsAwarded} reinforcement soldiers.",
                    Details = new BsonDocument
                {
                    { "playerId", nextPlayer.Id },
                    { "reinforcementsAwarded", reinforcementsAwarded },
                    { "roundNumber", game.RoundNumber }
                },
                    CreatedAt = DateTime.UtcNow
                });
            }

            // Return the updated game.
            return game;
        }


        // Allocates a participant's pending reinforcements to their countries.
        public async Task<Game> AllocateReinforcementsAsync(
            ObjectId gameId,
            string playerId,
            IReadOnlyDictionary<string, int> allocations)
        {
            // Validate the participant ID and allocation information.
            if (string.IsNullOrWhiteSpace(playerId))
            {
                throw new ArgumentException(
                    "A valid participant ID is required.",
                    nameof(playerId));
            }

            ArgumentNullException.ThrowIfNull(allocations);

            // Retrieve the latest saved game.
            var game = await _gameRepository.GetByIdAsync(gameId);

            if (game == null)
            {
                throw new InvalidOperationException(
                    "The requested game could not be found.");
            }

            // Reinforcements cannot be allocated after the game has ended.
            if (game.Status != GameStatus.InProgress)
            {
                throw new InvalidOperationException(
                    "Reinforcements cannot be allocated because the game is not active.");
            }

            // Only the participant whose turn is active may allocate soldiers.
            var currentPlayer = _turnManager.GetCurrentPlayer(game);

            if (currentPlayer.Id != playerId)
            {
                throw new InvalidOperationException(
                    "It is not this participant's turn.");
            }

            // Make sure the participant has reinforcements waiting to be allocated.
            int pendingReinforcements = currentPlayer.PendingReinforcements;

            if (pendingReinforcements <= 0)
            {
                throw new InvalidOperationException(
                    "This participant has no pending reinforcements to allocate.");
            }

            // Use ReinforcementService to validate and apply the allocations.
            _reinforcementService.AllocateReinforcements(
                game,
                playerId,
                allocations);

            // Clear the pending amount after successful allocation.
            currentPlayer.PendingReinforcements = 0;

            game.UpdatedAt = DateTime.UtcNow;

            // Save the updated soldier counts and participant information.
            bool updated = await _gameRepository.UpdateAsync(game);

            if (!updated)
            {
                throw new InvalidOperationException(
                    "The game could not be updated in the database.");
            }

            // Retrieve the latest event to maintain consecutive event numbers.
            var latestEvent = await _gameEventRepository.GetLatestAsync(gameId);

            int nextSequenceNumber =
                latestEvent == null ? 1 : latestEvent.SequenceNumber + 1;

            // Convert the allocations into a MongoDB document for event history.
            var allocationDetails = new BsonDocument();

            foreach (var allocation in allocations)
            {
                allocationDetails.Add(
                    allocation.Key,
                    allocation.Value);
            }

            // Record the reinforcement allocation.
            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = nextSequenceNumber,
                EventType = GameEventType.ReinforcementsAllocated,
                RoundNumber = game.RoundNumber,
                ActorPlayerId = playerId,
                Description =
                    $"{currentPlayer.DisplayName} allocated " +
                    $"{pendingReinforcements} reinforcement soldiers.",
                Details = new BsonDocument
        {
            { "playerId", playerId },
            { "totalAllocated", pendingReinforcements },
            { "allocations", allocationDetails }
        },
                CreatedAt = DateTime.UtcNow
            });

            // Return the updated game.
            return game;
        }

        // Completes a successful conquest and checks whether the game has ended.
        public async Task<Game> CompleteConquestAsync(
            ObjectId gameId,
            string playerId,
            string attackingCountryId,
            string defendingCountryId,
            int additionalSoldiersToTransfer)
        {
            // Retrieve the latest version of the game from MongoDB.
            var game = await _gameRepository.GetByIdAsync(gameId);

            if (game == null)
            {
                throw new InvalidOperationException(
                    "The requested game could not be found.");
            }

            // Find the defending country before changing its ownership.
            var defendingCountry = game.Countries.FirstOrDefault(
                country => country.CountryId == defendingCountryId);

            if (defendingCountry == null)
            {
                throw new InvalidOperationException(
                    "The defending country could not be found.");
            }

            // Remember the previous owner so we can record who was defeated.
            string previousOwnerId = defendingCountry.OwnerPlayerId;

            string conqueredCountryName = defendingCountry.CountryName;

            // Apply the conquest reward, transfer soldiers and change ownership.
            int conquestReward = _conquestService.ConquerCountry(
                game,
                playerId,
                attackingCountryId,
                defendingCountryId,
                additionalSoldiersToTransfer);

            // Check whether any participant has been eliminated or has won.
            var gameEndResult = _gameEndService.EvaluateGameEnd(game);

            // Save all changes to the game document.
            bool updated = await _gameRepository.UpdateAsync(game);

            if (!updated)
            {
                throw new InvalidOperationException(
                    "The game could not be updated in the database.");
            }

            // Find the latest event so new events receive consecutive sequence numbers.
            var latestEvent = await _gameEventRepository.GetLatestAsync(gameId);

            int nextSequenceNumber =
                latestEvent == null ? 1 : latestEvent.SequenceNumber + 1;

            // Record the successful conquest.
            await _gameEventRepository.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = nextSequenceNumber++,
                EventType = GameEventType.CountryConquered,
                RoundNumber = game.RoundNumber,
                ActorPlayerId = playerId,
                Description =
                    $"{conqueredCountryName} was conquered. " +
                    $"{conquestReward} bonus soldiers were awarded.",
                Details = new BsonDocument
                {
                    { "countryId", defendingCountryId },
                    { "previousOwnerId", previousOwnerId },
                    { "conquestReward", conquestReward },
                    { "additionalSoldiersTransferred", additionalSoldiersToTransfer }
                },
                CreatedAt = DateTime.UtcNow
            });

            // Record each participant who lost their final country.
            foreach (string eliminatedPlayerId in gameEndResult.EliminatedPlayerIds)
            {
                var eliminatedPlayer = game.Players.First(
                    player => player.Id == eliminatedPlayerId);

                await _gameEventRepository.CreateAsync(new GameEvent
                {
                    GameId = game.Id,
                    SequenceNumber = nextSequenceNumber++,
                    EventType = GameEventType.PlayerEliminated,
                    RoundNumber = game.RoundNumber,
                    ActorPlayerId = eliminatedPlayerId,
                    Description =
                        $"{eliminatedPlayer.DisplayName} has been eliminated.",
                    Details = new BsonDocument
            {
                { "eliminatedPlayerId", eliminatedPlayerId }
            },
                    CreatedAt = DateTime.UtcNow
                });
            }

            // Record the winner if the victory condition has been reached.
            if (gameEndResult.IsGameCompleted)
            {
                var winner = game.Players.First(
                    player => player.Id == gameEndResult.WinnerPlayerId);

                await _gameEventRepository.CreateAsync(new GameEvent
                {
                    GameId = game.Id,
                    SequenceNumber = nextSequenceNumber,
                    EventType = GameEventType.GameCompleted,
                    RoundNumber = game.RoundNumber,
                    ActorPlayerId = winner.Id,
                    Description =
                        $"{winner.DisplayName} has conquered all ten countries and won the game.",
                    Details = new BsonDocument { { "winnerPlayerId", winner.Id } },
                    CreatedAt = DateTime.UtcNow
                });
            }

            // Return the updated game, including its new ownership and status.
            return game;
        }


        // Creates a snapshot of a country for the new game.
        private GameCountry CreateGameCountry(
            Country country,
            string ownerPlayerId)
        {
            int startingSoldiers =
                _soldierCalculationService.CalculateStartingSoldiers(
                    country.Population);

            return new GameCountry
            {
                CountryId = country.Id,
                CountryName = country.CountryName,
                Population = country.Population,
                PopulationYear = country.PopulationYear,
                InitialSoldiers = startingSoldiers,
                Soldiers = startingSoldiers,
                OwnerPlayerId = ownerPlayerId
            };
        }

        // Uses the Fisher-Yates algorithm to randomly shuffle a list.
        private static void Shuffle<T>(IList<T> items)
        {
            for (int i = items.Count - 1; i > 0; i--)
            {
                int randomIndex = Random.Shared.Next(i + 1);

                (items[i], items[randomIndex]) =
                    (items[randomIndex], items[i]);
            }
        }

    }
}
