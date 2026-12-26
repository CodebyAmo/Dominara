
using Dominara.Models;
using Dominara.Repositories;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace Dominara.Controllers
{
    // Handles registration, login and logout for Dominara players.
    public class AccountController : Controller
    {
        private readonly UserAccountRepository _userRepository;
        private readonly IPasswordHasher<UserAccount> _passwordHasher;

        public AccountController(
            UserAccountRepository userRepository,
            IPasswordHasher<UserAccount> passwordHasher)
        {
            _userRepository = userRepository;
            _passwordHasher = passwordHasher;
        }

        // Displays the registration page.
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Play");
            }

            return View();
        }

        // Processes a new player's registration.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(
            string? displayName,
            string? email,
            string? password)
        {
            displayName = displayName?.Trim();
            email = email?.Trim();

            // Validate the player's display name.
            if (string.IsNullOrWhiteSpace(displayName) ||
                displayName.Length > 50)
            {
                ModelState.AddModelError(
                    "",
                    "Enter a commander name of 1 to 50 characters.");
            }

            // Validate the email address.
            if (string.IsNullOrWhiteSpace(email) ||
                email.Length > 254 ||
                !new EmailAddressAttribute().IsValid(email))
            {
                ModelState.AddModelError(
                    "",
                    "Enter a valid email address.");
            }

            // Validate password length before hashing.
            if (string.IsNullOrEmpty(password) ||
                password.Length < 8 ||
                password.Length > 128)
            {
                ModelState.AddModelError(
                    "",
                    "Your password must contain 8 to 128 characters.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.DisplayName = displayName;
                ViewBag.Email = email;
                return View();
            }

            // Store a consistent version for email comparisons.
            string normalizedEmail = email!.ToUpperInvariant();

            // Check whether the email is already registered.
            var existingUser =
                await _userRepository.GetByNormalizedEmailAsync(
                    normalizedEmail);

            if (existingUser != null)
            {
                ModelState.AddModelError(
                    "",
                    "An account with this email already exists.");

                ViewBag.DisplayName = displayName;
                ViewBag.Email = email;
                return View();
            }

            // Create the account without storing a plain-text password.
            var newUser = new UserAccount
            {
                DisplayName = displayName!,
                Email = email,
                NormalizedEmail = normalizedEmail,
                CreatedAtUtc = DateTime.UtcNow
            };

            // ASP.NET Core creates the password hash.
            newUser.PasswordHash =
                _passwordHasher.HashPassword(
                    newUser,
                    password!);

            try
            {
                // Save the registered user in MongoDB.
                await _userRepository.CreateAsync(newUser);
            }
            catch (MongoWriteException ex)
                when (ex.WriteError?.Category ==
                      ServerErrorCategory.DuplicateKey)
            {
                // Handle simultaneous registrations safely.
                ModelState.AddModelError(
                    "",
                    "An account with this email already exists.");

                ViewBag.DisplayName = displayName;
                ViewBag.Email = email;
                return View();
            }

            // Log the player in immediately after registration.
            await SignInPlayerAsync(newUser);

            return RedirectToAction("Index", "Play");
        }

        // Displays the login page.
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Play");
            }

            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // Authenticates a registered player.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(
            string? email,
            string? password,
            string? returnUrl = null)
        {
            email = email?.Trim();
            ViewBag.Email = email;
            ViewBag.ReturnUrl = returnUrl;

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrEmpty(password))
            {
                ModelState.AddModelError(
                    "",
                    "Please enter your email and password.");

                return View();
            }

            string normalizedEmail = email.ToUpperInvariant();

            // Retrieve the registered player.
            var user =
                await _userRepository.GetByNormalizedEmailAsync(
                    normalizedEmail);

            if (user == null)
            {
                ModelState.AddModelError(
                    "",
                    "Incorrect email or password.");

                return View();
            }

            // Verify against the stored password hash.
            var verificationResult =
                _passwordHasher.VerifyHashedPassword(
                    user,
                    user.PasswordHash,
                    password);

            if (verificationResult == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(
                    "",
                    "Incorrect email or password.");

                return View();
            }

            // Sign in the authenticated player.
            await SignInPlayerAsync(user);

            // Only redirect to local URLs to prevent open redirects.
            if (!string.IsNullOrWhiteSpace(returnUrl) &&
                Url.IsLocalUrl(returnUrl))
            {
                return LocalRedirect(returnUrl);
            }

            return RedirectToAction("Index", "Play");
        }

        // Logs out the currently authenticated player.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(
                CookieAuthenticationDefaults.AuthenticationScheme);

            return RedirectToAction("Login");
        }

        // Displays a message when a user lacks permission.
        [HttpGet]
        public IActionResult AccessDenied()
        {
            return Content(
                "Access denied. You do not have permission " +
                "to perform this action.");
        }

        // Creates the authentication identity and secure cookie.
        private async Task SignInPlayerAsync(UserAccount user)
        {
            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    user.Id.ToString()),

                new Claim(
                    ClaimTypes.Name,
                    user.DisplayName),

                new Claim(
                    ClaimTypes.Email,
                    user.Email)
            };

            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);

            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = false,
                    AllowRefresh = true
                });
        }
    }
}
