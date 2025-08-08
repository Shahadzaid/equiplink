using EquipLink.ApplicationDbContext;
using EquipLink.Models;
using EquipLink.ViewModels.AuthVMs;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EquipLink.Controllers
{
    public class AuthController : Controller
    {
        private readonly EquipmentDbContext _dbContext;

        public AuthController(EquipmentDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        // GET: /Auth/Login
        public IActionResult Login()
        {
            return View();
        }

        // POST: /Auth/Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                var user = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.UserEmail == model.UserEmail);

                if (user == null)
                {
                    ModelState.AddModelError("UserEmail", "Invalid credentials");
                    return View(model);
                }

                // Add try-catch for password verification
                bool isPasswordValid = false;
                try
                {
                    isPasswordValid = BCrypt.Net.BCrypt.Verify(model.UserPassword, user.UserPassword);
                }
                catch (Exception ex)
                {
                    // Log the error (you should implement proper logging)
                    Console.WriteLine($"Password verification error: {ex.Message}");
                    ModelState.AddModelError("UserPassword", "Authentication error. Please try again.");
                    return View(model);
                }

                if (!isPasswordValid)
                {
                    ModelState.AddModelError("UserPassword", "Invalid credentials");
                    return View(model);
                }

                // Check if user is active (UserIsActive is short? - 1 = active, 0 = inactive)
                if (user.UserIsActive != 1)
                {
                    ModelState.AddModelError("UserEmail", "Your account has been deactivated. Please contact support.");
                    return View(model);
                }

                // CRITICAL: Validate that the selected user type matches the user's actual type
                if (user.UserType != model.UserType)
                {
                    ModelState.AddModelError("UserType", "Invalid user type or credentials");
                    return View(model);
                }

                // Update last login date
                user.UserLastLoginDate = DateTime.Now;
                await _dbContext.SaveChangesAsync();

                // Create claims for the user
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                    new Claim(ClaimTypes.Name, $"{user.UserFname} {user.UserLname}"),
                    new Claim(ClaimTypes.Email, user.UserEmail),
                    new Claim(ClaimTypes.Role, user.UserType)
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var claimsPrincipal = new ClaimsPrincipal(claimsIdentity);

                // Configure cookie properties for "Remember Me"
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = model.RememberMe,
                    ExpiresUtc = model.RememberMe ? DateTimeOffset.UtcNow.AddDays(30) : DateTimeOffset.UtcNow.AddHours(1)
                };

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, claimsPrincipal, authProperties);

                // Redirect based on user type (now we know it's validated)
                switch (user.UserType)
                {
                    case "Admin":
                        TempData["success"] = "Logged in successfully as Admin";
                        return RedirectToAction("Dashboard", "Admin");
                    case "Customer":
                        TempData["success"] = "Logged in successfully as Customer";
                        return RedirectToAction("EquipmentIndex", "Front");
                    case "Provider":
                        TempData["success"] = "Logged in successfully as Provider";
                        return RedirectToAction("Home", "Provider");
                    default:
                        TempData["success"] = "Logged in successfully";
                        return RedirectToAction("Home", "EquipmentIndex");
                }
            }
            catch (Exception ex)
            {
                // Log the error (implement proper logging)
                Console.WriteLine($"Login error: {ex.Message}");
                ModelState.AddModelError("", "An error occurred during login. Please try again.");
                return View(model);
            }
        }

        public IActionResult Register()
        {
            return View();
        }

        // POST: /Auth/Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (model.UserType != "Provider")
            {
                ModelState.Remove(nameof(model.CoName));
                ModelState.Remove(nameof(model.CoEmail));
                ModelState.Remove(nameof(model.CoPhone));
                ModelState.Remove(nameof(model.CoTaxNumber));
            }

            if (!ModelState.IsValid)
            {
                foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                {
                    Console.WriteLine($"Validation error: {error.ErrorMessage}");
                }
                return View(model);
            }

            try
            {
                // Check if email already exists
                var existingUser = await _dbContext.Users
                    .FirstOrDefaultAsync(u => u.UserEmail == model.UserEmail);
                if (existingUser != null)
                {
                    ModelState.AddModelError("UserEmail", "Email already exists");
                    return View(model);
                }

                // Create new user (UserCreatedDate will be set by database default)
                var user = new User
                {
                    UserFname = model.UserFname,
                    UserLname = model.UserLname,
                    UserEmail = model.UserEmail,
                    UserPhone = model.UserPhone,
                    UserPassword = BCrypt.Net.BCrypt.HashPassword(model.UserPassword),
                    UserType = model.UserType
                    // UserIsActive and UserCreatedDate will be set by database defaults
                };

                _dbContext.Users.Add(user);
                await _dbContext.SaveChangesAsync();

                // Create company if user type is Provider
                if (model.UserType == "Provider")
                {
                    var company = new Company
                    {
                        UserId = user.UserId,
                        CoName = model.CoName,
                        CoEmail = model.CoEmail,
                        CoPhone = model.CoPhone,
                        CoTaxNumber = model.CoTaxNumber
                    };
                    _dbContext.Companies.Add(company);
                    await _dbContext.SaveChangesAsync();
                }

                // Sign in the user
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                    new Claim(ClaimTypes.Name, $"{user.UserFname} {user.UserLname}"),
                    new Claim(ClaimTypes.Email, user.UserEmail),
                    new Claim(ClaimTypes.Role, user.UserType)
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var claimsPrincipal = new ClaimsPrincipal(claimsIdentity);

                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, claimsPrincipal);

                // Redirect based on user type
                if (user.UserType == "Customer")
                {
                    TempData["success"] = "Registered successfully as a Customer.";
                    return RedirectToAction("Index", "Home");
                }
                else if (user.UserType == "Provider")
                {
                    TempData["success"] = "Registered successfully as a Provider.";
                    return RedirectToAction("Home", "Front");
                }

                TempData["success"] = "Registration completed successfully.";
                return RedirectToAction("Home", "Front");
            }
            catch (Exception ex)
            {
                // Log the error (implement proper logging)
                Console.WriteLine($"Registration error: {ex.Message}");
                ModelState.AddModelError("", "An error occurred during registration. Please try again.");
                return View(model);
            }
        }

        // POST: /Auth/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            TempData["success"] = "تم تسجيل الخروج";
            return RedirectToAction("Home", "Front");
        }
    }
}