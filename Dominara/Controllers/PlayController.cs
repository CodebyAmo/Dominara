using System.Security.Claims;
using Dominara.Models;
using Dominara.Repositories;
using Dominara.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;

namespace Dominara.Controllers
{
    // MVC gameplay controller. Games are publicly viewable, while
    // gameplay actions are restricted to the authenticated owner.
    public class PlayController : Controller
    {
        private readonly CountryRepository _countries;
        private readonly UserAccountRepository _accounts;
        private readonly GameRepository _games;
        private readonly GameEventRepository _events;
        private readonly GameService _gameService;
        private readonly SoldierTransferService _transfers;
        private readonly BattleService _battles;
        private readonly NpcSimulationService _npcSimulation;

        public PlayController(
            CountryRepository countries,
            UserAccountRepository accounts,
            GameRepository games,
            GameEventRepository events,
            GameService gameService,
            SoldierTransferService transfers,
            BattleService battles,
            NpcSimulationService npcSimulation)
        {
            _countries = countries;
            _accounts = accounts;
            _games = games;
            _events = events;
            _gameService = gameService;
            _transfers = transfers;
            _battles = battles;
            _npcSimulation = npcSimulation;
        }

        // Landing page: list available starting countries.
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var countries = await _countries.GetActiveCountriesAsync();
            return View(countries.OrderBy(c => c.CountryName).ToList());
        }

        // Only registered players can create games. The game is owned by
        // the account ID from ASP.NET Core's authenticated identity.
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(string countryId, string displayName)
        {
            if (string.IsNullOrWhiteSpace(countryId))
                return RedirectToAction(nameof(Index));

            // Do not accept an account identifier from the form or URL.
            // Look up the player using their signed authentication ticket.
            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!ObjectId.TryParse(accountId, out var parsedAccountId))
                return Challenge();

            var account = await _accounts.GetByIdAsync(parsedAccountId);
            if (account == null)
                return Challenge();

            // Allow a campaign nickname, but keep ownership tied to the
            // authenticated account, not this user-editable display name.
            displayName = string.IsNullOrWhiteSpace(displayName)
                ? account.DisplayName
                : displayName.Trim();

            if (displayName.Length > 40)
                displayName = displayName[..40];

            try
            {
                var game = await _gameService.CreateGameAsync(
                    account.Id.ToString(), displayName, countryId);

                return RedirectToAction(nameof(Game),
                    new { id = game.Id.ToString() });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // Public read-only page. Authenticated owners can also play.
        // Older games created with temporary browser tokens stay read-only.
        [HttpGet]
        public async Task<IActionResult> Game(string id, string? notice = null)
        {
            if (!ObjectId.TryParse(id, out var gameId))
                return NotFound();

            var game = await _games.GetByIdAsync(gameId);
            if (game == null)
                return NotFound();

            var events = await _events.GetByGameIdAsync(gameId);
            return View(new PlayGameViewModel
            {
                Game = game,
                Events = events.TakeLast(80).ToList(),
                CanControl = IsOwner(game),
                Notice = notice
            });
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Allocate(
            string id, Dictionary<string, int> allocations)
        {
            return HumanActionAsync(id, async (game, human) =>
            {
                await _gameService.AllocateReinforcementsAsync(
                    game.Id, human.Id, allocations);
            }, "Reinforcements allocated.");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Transfer(
            string id, string fromCountryId, string toCountryId,
            int numberOfSoldiers)
        {
            return HumanActionAsync(id, async (game, human) =>
            {
                _transfers.TransferSoldiers(game, human.Id,
                    fromCountryId, toCountryId, numberOfSoldiers);
                await SaveAsync(game);
                await AppendEventAsync(game, GameEventType.SoldiersTransferred,
                    human.Id,
                    $"{human.DisplayName} transferred {numberOfSoldiers} soldiers between controlled countries.",
                    new BsonDocument
                    {
                        { "fromCountryId", fromCountryId },
                        { "toCountryId", toCountryId },
                        { "soldiers", numberOfSoldiers }
                    });
            }, "Soldiers transferred.");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Attack(string id, string attackingCountryId,
            string defendingCountryId)
        {
            return HumanActionAsync(id, async (game, human) =>
            {
                if (human.PendingReinforcements > 0)
                    throw new InvalidOperationException(
                        "Allocate your reinforcements before attacking.");

                _battles.StartAttack(game, human.Id,
                    attackingCountryId, defendingCountryId);
                await SaveAsync(game);
                await AppendEventAsync(game, GameEventType.AttackDeclared,
                    human.Id, $"{human.DisplayName} declared an attack!",
                    new BsonDocument
                    {
                        { "attackingCountryId", attackingCountryId },
                        { "defendingCountryId", defendingCountryId }
                    });
            }, "Attack declared. Roll the dice to fight.");
        }

        // Exactly one dice phase per click so the battle remains visible.
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Roll(string id)
        {
            return HumanActionAsync(id, async (game, human) =>
            {
                if (!game.IsAttackInProgress ||
                    game.ActiveAttackerPlayerId != human.Id)
                    throw new InvalidOperationException("There is no human attack to resolve.");

                var phase = _battles.ResolveBattlePhase(game);
                await SaveAsync(game);

                var attackingName = game.Countries.First(c =>
                    c.CountryId == phase.AttackingCountryId).CountryName;
                var defendingName = game.Countries.First(c =>
                    c.CountryId == phase.DefendingCountryId).CountryName;

                string summary = phase.Outcome == BattleOutcome.DefenderDefeated
                    ? $"{attackingName} defeated {defendingName}! Choose the conquest transfer."
                    : phase.Outcome == BattleOutcome.AttackerStopped
                        ? $"{attackingName} can no longer attack {defendingName}."
                        : $"{attackingName} attacked {defendingName}: " +
                          $"attacker lost {phase.AttackerLosses}, defender lost {phase.DefenderLosses}.";

                await AppendEventAsync(game, GameEventType.BattleResolved,
                    human.Id, summary,
                    new BsonDocument
                    {
                        { "attackingCountryId", phase.AttackingCountryId },
                        { "defendingCountryId", phase.DefendingCountryId },
                        { "attackerDice", new BsonArray(phase.AttackerDice.Select(n => (BsonValue)new BsonInt32(n))) },
                        { "defenderDice", new BsonArray(phase.DefenderDice.Select(n => (BsonValue)new BsonInt32(n))) },
                        { "attackerLosses", phase.AttackerLosses },
                        { "defenderLosses", phase.DefenderLosses },
                        { "outcome", phase.Outcome.ToString() }
                    });
            }, "Battle phase resolved.");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Stop(string id)
        {
            return HumanActionAsync(id, async (game, human) =>
            {
                if (game.IsAttackInProgress &&
                    game.Countries.Any(c =>
                        c.CountryId == game.ActiveDefendingCountryId &&
                        c.Soldiers == 0))
                    throw new InvalidOperationException(
                        "The defender has been defeated. Complete the conquest instead.");

                _battles.StopAttack(game, human.Id);
                await SaveAsync(game);
                await AppendEventAsync(game, GameEventType.BattleResolved,
                    human.Id, $"{human.DisplayName} voluntarily stopped the attack.",
                    new BsonDocument { { "outcome", "StoppedByHuman" } });
            }, "Attack stopped. You can now end your turn.");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Conquer(string id, int additionalSoldiersToTransfer)
        {
            return HumanActionAsync(id, async (game, human) =>
            {
                if (!game.IsAttackInProgress ||
                    game.ActiveAttackerPlayerId != human.Id ||
                    string.IsNullOrWhiteSpace(game.ActiveAttackingCountryId) ||
                    string.IsNullOrWhiteSpace(game.ActiveDefendingCountryId))
                    throw new InvalidOperationException("No conquered country is awaiting transfer.");

                await _gameService.CompleteConquestAsync(game.Id, human.Id,
                    game.ActiveAttackingCountryId,
                    game.ActiveDefendingCountryId,
                    additionalSoldiersToTransfer);
            }, "Country conquered!");
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> EndTurn(string id)
        {
            return HumanActionAsync(id, async (game, human) =>
            {
                await _gameService.AdvanceTurnAsync(game.Id, human.Id);
            }, "Your turn has ended. Watch the NPCs play.");
        }

        // A single NPC step. JavaScript calls this repeatedly for fast-forward,
        // displaying decisions and battle phases along the way.
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SimulateStep(string id)
        {
            if (!ObjectId.TryParse(id, out var gameId))
                return BadRequest(new { error = "Invalid game ID." });

            var game = await _games.GetByIdAsync(gameId);
            if (game == null)
                return NotFound();
            if (!IsOwner(game))
                return StatusCode(403, new { error = "This game is read-only for visitors." });

            if (game.Status == GameStatus.Completed)
                return Json(new
                {
                    finished = true,
                    humanTurn = false,
                    message = "The game is complete.",
                    events = Array.Empty<object>()
                });

            var current = game.Players[game.CurrentTurnIndex];
            if (current.Type != PlayerType.NPC)
                return Json(new
                {
                    finished = true,
                    humanTurn = true,
                    message = "It is your turn.",
                    events = Array.Empty<object>()
                });

            try
            {
                var result = await _npcSimulation.ProcessNextNpcTurnAsync(
                    gameId, HttpContext.RequestAborted);

                return Json(new
                {
                    finished = result.IsHumanTurn || result.IsGameCompleted,
                    humanTurn = result.IsHumanTurn,
                    result.StepType,
                    result.Message,
                    events = result.NewEvents.Select(e => new
                    {
                        type = e.EventType.ToString(),
                        description = e.Description
                    }).ToList()
                });
            }
            catch (Exception ex) when (ex is InvalidOperationException ||
                                      ex is HttpRequestException)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        // All human actions go through the same ownership and turn checks.
        private async Task<IActionResult> HumanActionAsync(string id,
            Func<Game, GamePlayer, Task> action, string successMessage)
        {
            if (!ObjectId.TryParse(id, out var gameId))
                return NotFound();

            var game = await _games.GetByIdAsync(gameId);
            if (game == null)
                return NotFound();
            if (!IsOwner(game))
                return StatusCode(403, "This game is read-only for visitors.");

            try
            {
                if (game.Status != GameStatus.InProgress)
                    throw new InvalidOperationException("This game has finished.");

                var human = game.Players.Single(p => p.Type == PlayerType.Human);
                if (game.CurrentTurnIndex < 0 ||
                    game.CurrentTurnIndex >= game.Players.Count ||
                    game.Players[game.CurrentTurnIndex].Id != human.Id)
                    throw new InvalidOperationException("It is not the human player's turn.");

                await action(game, human);
                return RedirectToAction(nameof(Game),
                    new { id, notice = successMessage });
            }
            catch (InvalidOperationException ex)
            {
                return RedirectToAction(nameof(Game),
                    new { id, notice = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return RedirectToAction(nameof(Game),
                    new { id, notice = ex.Message });
            }
        }

        // Account authorization: authenticate the request, then compare
        // the signed-in account with BOTH recorded ownership fields.
        // Anonymous visitors and other accounts may view, never control.
        private bool IsOwner(Game game)
        {
            if (User.Identity?.IsAuthenticated != true)
                return false;

            string? accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return false;

            var humanPlayer = game.Players.FirstOrDefault(
                p => p.Type == PlayerType.Human);

            return humanPlayer != null &&
                   string.Equals(game.CreatedBy, accountId,
                       StringComparison.Ordinal) &&
                   string.Equals(humanPlayer.UserId, accountId,
                       StringComparison.Ordinal);
        }

        private async Task SaveAsync(Game game)
        {
            if (!await _games.UpdateAsync(game))
                throw new InvalidOperationException("The game could not be saved.");
        }

        private async Task AppendEventAsync(Game game, GameEventType type,
            string actorId, string description, BsonDocument? details = null)
        {
            var last = await _events.GetLatestAsync(game.Id);
            await _events.CreateAsync(new GameEvent
            {
                GameId = game.Id,
                SequenceNumber = (last?.SequenceNumber ?? 0) + 1,
                EventType = type,
                RoundNumber = game.RoundNumber,
                ActorPlayerId = actorId,
                Description = description,
                Details = details ?? new BsonDocument(),
                CreatedAt = DateTime.UtcNow
            });
        }
    }
}
