
using Dominara.Models;
using Dominara.Repositories;
using Dominara.Services;
using Microsoft.AspNetCore.Mvc;

namespace Dominara.Controllers
{
    // Development-only integration tests.
    // Uses newly created games without modifying existing test games.
    public class CriticalGameplayTestController : Controller
    {
        private readonly IWebHostEnvironment _environment;
        private readonly CountryRepository _countries;
        private readonly GameRepository _games;
        private readonly GameEventRepository _events;
        private readonly GameService _gameService;
        private readonly BattleService _battleService;

        public CriticalGameplayTestController(
            IWebHostEnvironment environment,
            CountryRepository countries,
            GameRepository games,
            GameEventRepository events,
            GameService gameService,
            BattleService battleService)
        {
            _environment = environment;
            _countries = countries;
            _games = games;
            _events = events;
            _gameService = gameService;
            _battleService = battleService;
        }

        [HttpGet]
        public async Task<IActionResult> Run()
        {
            if (!_environment.IsDevelopment())
                return NotFound();

            var results = new List<TestResult>();

            try
            {
                await TestHumanTurnAsync();
                results.Add(new TestResult(
                    "Human turn, reinforcements, attack stopping and turn advancement",
                    true, "PASSED"));
            }
            catch (Exception ex)
            {
                results.Add(new TestResult(
                    "Human turn, reinforcements, attack stopping and turn advancement",
                    false, ex.Message));
            }

            try
            {
                await TestCompleteVictoryAsync();
                results.Add(new TestResult(
                    "Human conquest, winner, completed game and events",
                    true, "PASSED"));
            }
            catch (Exception ex)
            {
                results.Add(new TestResult(
                    "Human conquest, winner, completed game and events",
                    false, ex.Message));
            }

            return Json(new
            {
                overall = results.All(r => r.Passed)
                    ? "PASSED" : "FAILED",
                results
            });
        }

        // Tests the main human-player turn, including rules that
        // prevent invalid actions.
        private async Task TestHumanTurnAsync()
        {
            var countries = await _countries.GetActiveCountriesAsync();

            Check(countries.Count >= 10,
                "At least ten active countries are required.");

            var game = await _gameService.CreateGameAsync(
                "TEST_CRITICAL_HUMAN_TURN",
                "Critical Human Tester",
                countries[0].Id);

            Check(game.Players.Count == 10 && game.Countries.Count == 10,
                "Game creation did not produce ten players and countries.");

            var human = game.Players.Single(
                p => p.Type == PlayerType.Human);

            var npc = game.Players.First(
                p => p.Type == PlayerType.NPC);

            var humanCountry = game.Countries.Single(
                c => c.OwnerPlayerId == human.Id);

            var target = game.Countries.First(
                c => c.OwnerPlayerId != human.Id);

            // Prepare a controlled Round 2 human turn.
            game.RoundNumber = 2;
            game.CurrentTurnIndex = game.Players.FindIndex(
                p => p.Id == human.Id);

            human.PendingReinforcements = 2;
            human.LastReinforcementRound = 2;
            human.HasAttackedThisTurn = false;

            humanCountry.Soldiers = 10;
            target.Soldiers = 1;

            Check(await _games.UpdateAsync(game),
                "Could not save the human-turn test game.");

            // Another participant must not be able to end this turn.
            bool wrongPlayerRejected = await RejectsAsync(async () =>
            {
                await _gameService.AdvanceTurnAsync(game.Id, npc.Id);
            });

            Check(wrongPlayerRejected,
                "The game allowed another participant to end the human turn.");

            // Pending reinforcements must be allocated first.
            bool pendingRejected = await RejectsAsync(async () =>
            {
                await _gameService.AdvanceTurnAsync(game.Id, human.Id);
            });

            Check(pendingRejected,
                "The game allowed a turn to end with pending reinforcements.");

            // Allocate both soldiers to the human's country.
            game = await _gameService.AllocateReinforcementsAsync(
                game.Id,
                human.Id,
                new Dictionary<string, int>
                {
                    [humanCountry.CountryId] = 2
                });

            humanCountry = game.Countries.Single(
                c => c.CountryId == humanCountry.CountryId);

            Check(humanCountry.Soldiers == 12,
                "Reinforcements were not added correctly.");

            Check(game.Players.Single(p => p.Id == human.Id)
                .PendingReinforcements == 0,
                "Pending reinforcements were not cleared.");

            // Start an attack without resolving it.
            _battleService.StartAttack(
                game,
                human.Id,
                humanCountry.CountryId,
                target.CountryId);

            Check(game.IsAttackInProgress,
                "The attack was not started.");

            Check(await _games.UpdateAsync(game),
                "Could not persist the active human attack.");

            // The human must not end a turn during an active attack.
            bool activeAttackRejected = await RejectsAsync(async () =>
            {
                await _gameService.AdvanceTurnAsync(game.Id, human.Id);
            });

            Check(activeAttackRejected,
                "The game allowed a turn to end during an active attack.");

            // Voluntarily stop the attack.
            _battleService.StopAttack(game, human.Id);

            Check(!game.IsAttackInProgress,
                "The attack did not stop.");

            Check(await _games.UpdateAsync(game),
                "Could not persist the stopped attack.");

            // Starting a second attack in the same turn is forbidden.
            bool secondAttackRejected = false;

            try
            {
                _battleService.StartAttack(
                    game,
                    human.Id,
                    humanCountry.CountryId,
                    target.CountryId);
            }
            catch (InvalidOperationException)
            {
                secondAttackRejected = true;
            }

            Check(secondAttackRejected,
                "The human was allowed to attack twice in one turn.");

            // Finish the human turn successfully.
            var advanced = await _gameService.AdvanceTurnAsync(
                game.Id, human.Id);

            var nextPlayer = advanced.Players[
                advanced.CurrentTurnIndex];

            Check(nextPlayer.Id != human.Id,
                "The turn did not advance.");

            var savedEvents = await _events.GetByGameIdAsync(game.Id);

            Check(savedEvents.Any(e =>
                e.EventType == GameEventType.TurnAdvanced),
                "The turn advancement event was not saved.");
        }

        // Tests an actual saved conquest that ends the game.
        private async Task TestCompleteVictoryAsync()
        {
            var countries = await _countries.GetActiveCountriesAsync();

            var game = await _gameService.CreateGameAsync(
                "TEST_CRITICAL_FINAL_VICTORY",
                "Critical Victory Tester",
                countries[0].Id);

            var human = game.Players.Single(
                p => p.Type == PlayerType.Human);

            var attackingCountry = game.Countries.Single(
                c => c.OwnerPlayerId == human.Id);

            var defendingCountry = game.Countries.First(
                c => c.OwnerPlayerId != human.Id);

            // Give the human nine countries, leaving one
            // final enemy territory to conquer.
            foreach (var country in game.Countries)
            {
                if (country.CountryId != defendingCountry.CountryId)
                    country.OwnerPlayerId = human.Id;
            }

            attackingCountry.Soldiers = 100;
            defendingCountry.Soldiers = 1;

            game.CurrentTurnIndex = game.Players.FindIndex(
                p => p.Id == human.Id);

            human.HasAttackedThisTurn = false;
            human.PendingReinforcements = 0;

            Check(await _games.UpdateAsync(game),
                "Could not prepare the final conquest test.");

            _battleService.StartAttack(
                game,
                human.Id,
                attackingCountry.CountryId,
                defendingCountry.CountryId);

            BattleOutcome outcome = BattleOutcome.Ongoing;
            int phases = 0;

            // Roll until the battle ends, with a safety limit.
            while (outcome == BattleOutcome.Ongoing && phases < 200)
            {
                var phase = _battleService.ResolveBattlePhase(game);
                outcome = phase.Outcome;
                phases++;
            }

            Check(outcome == BattleOutcome.DefenderDefeated,
                "The final defender was not defeated.");

            // CompleteConquestAsync reloads the game from MongoDB,
            // so save the resolved battle first.
            Check(await _games.UpdateAsync(game),
                "Could not persist the final battle.");

            game = await _gameService.CompleteConquestAsync(
                game.Id,
                human.Id,
                attackingCountry.CountryId,
                defendingCountry.CountryId,
                0);

            Check(game.Status == GameStatus.Completed,
                "The game did not reach Completed status.");

            Check(game.WinnerPlayerId == human.Id,
                "The correct winner was not recorded.");

            Check(game.Countries.All(c => c.OwnerPlayerId == human.Id),
                "The winner does not own all ten countries.");

            var persisted = await _games.GetByIdAsync(game.Id);

            Check(persisted != null &&
                  persisted.Status == GameStatus.Completed &&
                  persisted.WinnerPlayerId == human.Id,
                "The completed game was not saved correctly.");

            var savedEvents = await _events.GetByGameIdAsync(game.Id);

            Check(savedEvents.Any(e =>
                e.EventType == GameEventType.CountryConquered),
                "The final conquest event was not saved.");

            Check(savedEvents.Any(e =>
                e.EventType == GameEventType.GameCompleted),
                "The game completion event was not saved.");

            // Nobody can continue a completed game.
            bool completedGameRejected = await RejectsAsync(async () =>
            {
                await _gameService.AdvanceTurnAsync(game.Id, human.Id);
            });

            Check(completedGameRejected,
                "The game allowed another turn after completion.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static async Task<bool> RejectsAsync(Func<Task> action)
        {
            try
            {
                await action();
                return false;
            }
            catch (InvalidOperationException)
            {
                return true;
            }
        }

        private sealed record TestResult(
            string Name,
            bool Passed,
            string Detail);
    }
}
