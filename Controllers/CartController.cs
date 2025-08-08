using EquipLink.ApplicationDbContext;
using EquipLink.Models;
using EquipLink.ViewModels.CartVMs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;

namespace EquipLink.Controllers
{
    [Authorize]
    public class CartController : Controller
    {
        private readonly EquipmentDbContext _dbContext;
        private readonly ILogger<CartController> _logger;
        private const string CartSessionKey = "Cart";

        public CartController(EquipmentDbContext dbContext, ILogger<CartController> logger)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCartAjax(int equipmentId, int quantity = 1)
        {
            if (quantity <= 0)
            {
                return Json(new { success = false, message = "Quantity must be greater than 0" });
            }

            try
            {
                var equipment = await _dbContext.Equipment.FindAsync(equipmentId);
                if (equipment == null)
                {
                    _logger.LogWarning("Equipment with ID {EquipmentId} not found", equipmentId);
                    return Json(new { success = false, message = "Equipment not found" });
                }

                var cart = GetCart();
                var cartItemKey = equipmentId.ToString();

                if (cart.ContainsKey(cartItemKey))
                {
                    cart[cartItemKey].Quantity += quantity;
                    _logger.LogInformation("Updated quantity for equipment {EquipmentId} in cart", equipmentId);
                }
                else
                {
                    cart[cartItemKey] = new CartItem
                    {
                        Quantity = quantity,
                        StartDate = equipment.EquType == "rent" ? DateTime.Now.AddDays(2) : null,
                        EndDate = equipment.EquType == "rent" ? DateTime.Now.AddDays(4) : null
                    };
                    _logger.LogInformation("Added new equipment {EquipmentId} to cart", equipmentId);
                }

                SaveCart(cart);
                var cartCount = GetCartTotal(HttpContext.Session);

                return Json(new
                {
                    success = true,
                    message = $"{equipment.EquName} added to cart successfully!",
                    cartCount = cartCount,
                    equipmentName = equipment.EquName
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding equipment {EquipmentId} to cart", equipmentId);
                return Json(new { success = false, message = "An error occurred while adding item to cart" });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCart(UpdateCartRequest request)
        {
            if (!ModelState.IsValid)
            {
                // Only show toastr for non-AJAX requests
                if (!Request.Headers.ContainsKey("X-Requested-With"))
                {
                    TempData["Error"] = "Invalid cart update request";
                }
                return RedirectToAction("View");
            }
            try
            {
                var cart = GetCart();
                var cartItemKey = request.EquipmentId.ToString();
                if (cart.ContainsKey(cartItemKey))
                {
                    if (request.Quantity <= 0)
                    {
                        cart.Remove(cartItemKey);
                        _logger.LogInformation("Removed equipment {EquipmentId} from cart", request.EquipmentId);
                    }
                    else
                    {
                        cart[cartItemKey].Quantity = request.Quantity;
                        var equipment = await _dbContext.Equipment.FindAsync(request.EquipmentId);
                        if (equipment != null && equipment.EquType == "rent")
                        {
                            // Validate rental dates
                            if (request.StartDate.HasValue && request.EndDate.HasValue)
                            {
                                if (request.StartDate >= request.EndDate)
                                {
                                    // Only show toastr for non-AJAX requests
                                    if (!Request.Headers.ContainsKey("X-Requested-With"))
                                    {
                                        TempData["Error"] = "End date must be after start date";
                                    }
                                    return RedirectToAction("View");
                                }
                                if (request.StartDate < DateTime.Today)
                                {
                                    // Only show toastr for non-AJAX requests
                                    if (!Request.Headers.ContainsKey("X-Requested-With"))
                                    {
                                        TempData["Error"] = "Start date cannot be in the past";
                                    }
                                    return RedirectToAction("View");
                                }
                            }
                            cart[cartItemKey].StartDate = request.StartDate;
                            cart[cartItemKey].EndDate = request.EndDate;
                        }
                        _logger.LogInformation("Updated equipment {EquipmentId} in cart", request.EquipmentId);
                    }
                    SaveCart(cart);

                    // Only show success toastr for non-AJAX requests
                    if (!Request.Headers.ContainsKey("X-Requested-With"))
                    {
                        TempData["Success"] = "Cart updated successfully!";
                    }
                }
                else
                {
                    // Only show toastr for non-AJAX requests
                    if (!Request.Headers.ContainsKey("X-Requested-With"))
                    {
                        TempData["Error"] = "Item not found in cart";
                    }
                }
                return RedirectToAction("View");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating cart for equipment {EquipmentId}", request.EquipmentId);
                // Only show toastr for non-AJAX requests
                if (!Request.Headers.ContainsKey("X-Requested-With"))
                {
                    TempData["Error"] = "An error occurred while updating cart";
                }
                return RedirectToAction("View");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveFromCart(int equipmentId)
        {
            try
            {
                var cart = GetCart();
                var cartItemKey = equipmentId.ToString();

                if (cart.ContainsKey(cartItemKey))
                {
                    cart.Remove(cartItemKey);
                    SaveCart(cart);
                    _logger.LogInformation("Removed equipment {EquipmentId} from cart", equipmentId);
                    TempData["Success"] = "Item removed from cart successfully!";
                }
                else
                {
                    TempData["Error"] = "Item not found in cart";
                }

                return RedirectToAction("View");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error removing equipment {EquipmentId} from cart", equipmentId);
                TempData["Error"] = "An error occurred while removing item from cart";
                return RedirectToAction("View");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ClearCart()
        {
            try
            {
                HttpContext.Session.Remove(CartSessionKey);
                _logger.LogInformation("Cart cleared for user {UserId}", GetCurrentUserId());
                TempData["Success"] = "Cart cleared successfully!";
                return RedirectToAction("View");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error clearing cart");
                TempData["Error"] = "An error occurred while clearing cart";
                return RedirectToAction("View");
            }
        }

        [HttpGet]
        public static int GetCartTotal(ISession session)
        {
            var cartJson = session.GetString(CartSessionKey);
            if (string.IsNullOrEmpty(cartJson))
                return 0;

            try
            {
                var cart = JsonSerializer.Deserialize<Dictionary<string, CartItem>>(cartJson);
                return cart?.Count ?? 0;
            }
            catch
            {
                return 0;
            }
        }

        [HttpGet]
        public async Task<IActionResult> View()
        {
            try
            {
                var cart = GetCart();
                var cartItems = new List<CartItemViewModel>();

                foreach (var item in cart)
                {
                    if (!int.TryParse(item.Key, out int equipmentId))
                        continue;

                    var equipment = await _dbContext.Equipment
                        .Include(e => e.Provider)
                        .FirstOrDefaultAsync(e => e.EquId == equipmentId);

                    if (equipment == null)
                        continue;

                    var price = equipment.EquPrice;
                    var quantity = item.Value.Quantity;
                    var startDate = item.Value.StartDate ?? DateTime.Now.AddDays(2);
                    var endDate = item.Value.EndDate ?? DateTime.Now.AddDays(4);
                    var subtotal = price * quantity;

                    if (equipment.EquType == "rent" && item.Value.StartDate.HasValue && item.Value.EndDate.HasValue)
                    {
                        var days = Math.Max(1, (endDate - startDate).Days);
                        subtotal = price * days * quantity;
                    }

                    cartItems.Add(new CartItemViewModel
                    {
                        Equipment = equipment,
                        Quantity = quantity,
                        Subtotal = subtotal,
                        Type = equipment.EquType == "rent" ? "Rent" : "Buy",
                        DailyRate = equipment.EquPrice,
                        StartDate = startDate,
                        EndDate = endDate,
                        ProviderName = equipment.Provider?.UserFname + " " + equipment.Provider?.UserLname
                    });
                }

                var total = await GetCartTotalAll();
                var viewModel = new CartViewModel
                {
                    CartItems = cartItems,
                    Total = total
                };

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error displaying cart");
                TempData["Error"] = "An error occurred while loading cart";
                return View(new CartViewModel());
            }
        }

        [HttpGet]
        public async Task<decimal> GetCartTotalAll()
        {
            var cart = GetCart();
            decimal total = 0;

            foreach (var item in cart)
            {
                if (!int.TryParse(item.Key, out int equipmentId))
                    continue;

                var equipment = await _dbContext.Equipment.FindAsync(equipmentId);
                if (equipment == null)
                    continue;

                var price = equipment.EquPrice;
                var quantity = item.Value.Quantity;

                if (equipment.EquType == "rent" && item.Value.StartDate.HasValue && item.Value.EndDate.HasValue)
                {
                    var days = Math.Max(1, (item.Value.EndDate.Value - item.Value.StartDate.Value).Days);
                    total += price * days * quantity;
                }
                else
                {
                    total += price * quantity;
                }
            }

            return total;
        }

        [HttpGet]
        public async Task<IActionResult> ShowCheckout()
        {
            try
            {
                var cart = GetCart();
                if (!cart.Any())
                {
                    TempData["Error"] = "Your cart is empty.";
                    return RedirectToAction("View");
                }

                var cartItems = new List<CartItemViewModel>();
                foreach (var item in cart)
                {
                    if (!int.TryParse(item.Key, out int equipmentId))
                        continue;

                    // FIX 1: Include Provider in the query
                    var equipment = await _dbContext.Equipment
                        .Include(e => e.Provider)  // Add this line
                        .FirstOrDefaultAsync(e => e.EquId == equipmentId);

                    if (equipment == null)
                        continue;

                    var price = equipment.EquPrice;
                    var quantity = item.Value.Quantity;
                    var subtotal = price * quantity;

                    // FIX 2: Use actual cart dates and calculate subtotal correctly
                    var startDate = item.Value.StartDate ?? DateTime.Now.AddDays(2);
                    var endDate = item.Value.EndDate ?? DateTime.Now.AddDays(4);

                    if (equipment.EquType == "rent" && item.Value.StartDate.HasValue && item.Value.EndDate.HasValue)
                    {
                        var days = Math.Max(1, (endDate - startDate).Days);
                        subtotal = price * days * quantity;
                    }

                    cartItems.Add(new CartItemViewModel
                    {
                        Equipment = equipment,
                        Quantity = quantity,
                        Subtotal = subtotal,
                        Type = equipment.EquType == "rent" ? "Rent" : "Buy",
                        DailyRate = equipment.EquPrice,
                        StartDate = startDate,  // FIX 3: Use actual dates from cart
                        EndDate = endDate,      // FIX 3: Use actual dates from cart
                        ProviderName = equipment.Provider?.UserFname + " " + equipment.Provider?.UserLname
                    });
                }

                var total = await GetCartTotalAll();
                var userId = GetCurrentUserId();
                var addresses = await _dbContext.Addresses
                    .Where(a => a.UserId == userId)
                    .ToListAsync();

                var viewModel = new CheckoutViewModel
                {
                    CartItems = cartItems,
                    Total = total,
                    Addresses = addresses
                };

                return View(viewModel);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error displaying checkout");
                TempData["Error"] = "An error occurred while loading checkout";
                return RedirectToAction("View");
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(CheckoutRequestModel model)
        {
            // Clear credit card validation errors if payment method is Cash
            if (model.PaymentMethod == "Cash")
            {
                ModelState.Remove("CardNumber");
                ModelState.Remove("CardExpiry");
                ModelState.Remove("CardCVC");
            }

            if (!ModelState.IsValid)
            {
                // Log validation errors for debugging
                foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                {
                    _logger.LogWarning("Model validation error: {Error}", error.ErrorMessage);
                }

                // Find the first invalid field and add it to TempData
                var firstError = ModelState.Keys.FirstOrDefault(key => ModelState[key].Errors.Count > 0);
                if (firstError != null)
                {
                    TempData["FocusField"] = firstError;
                }

                TempData["Error"] = "Please correct the errors and try again.";
                return RedirectToAction("ShowCheckout");
            }

            try
            {
                var cart = GetCart();
                if (!cart.Any())
                {
                    TempData["Error"] = "Your cart is empty.";
                    return RedirectToAction("View");
                }

                var userId = GetCurrentUserId();
                var total = await GetCartTotalAll();

                // Handle billing address
                var billingAddress = await SaveAddress(model.BillingAddress, model.BillingAddressSelect, userId);

                // Handle shipping address
                var shippingAddress = model.SameAsBilling ? billingAddress :
                    await SaveAddress(model.ShippingAddress, model.ShippingAddressSelect, userId);

                // Get provider ID from first equipment - Fixed nullable conversion
                int? providerId = null;
                foreach (var item in cart)
                {
                    if (int.TryParse(item.Key, out int equipmentId))
                    {
                        var equipment = await _dbContext.Equipment.FindAsync(equipmentId);
                        if (equipment != null)
                        {
                            providerId = equipment.ProviderId;
                            break;
                        }
                    }
                }

                using var transaction = await _dbContext.Database.BeginTransactionAsync();
                try
                {
                    // Create order - Fixed nullable conversion and removed non-existent properties
                    var order = new Order
                    {
                        OrdTotalPrice = total,
                        OrdStatus = "Pending",
                        OrdCreatedDate = DateTime.Now,
                        OrdNotes = model.PaymentNotes,
                        CustomerId = userId,
                        ProviderId = providerId.HasValue ? providerId.Value : 0 // Handle nullable conversion
                    };

                    _dbContext.Orders.Add(order);
                    await _dbContext.SaveChangesAsync();

                    // Create order equipment entries
                    foreach (var item in cart)
                    {
                        if (!int.TryParse(item.Key, out int equipmentId))
                            continue;

                        var equipment = await _dbContext.Equipment.FindAsync(equipmentId);
                        if (equipment == null)
                            continue;

                        var unitPrice = equipment.EquPrice;
                        var subtotal = unitPrice * item.Value.Quantity;

                        // Calculate rental subtotal if applicable
                        if (equipment.EquType == "rent" && item.Value.StartDate.HasValue && item.Value.EndDate.HasValue)
                        {
                            var days = Math.Max(1, (item.Value.EndDate.Value - item.Value.StartDate.Value).Days);
                            subtotal = unitPrice * days * item.Value.Quantity;
                        }

                        var orderEquipment = new Orderequipment
                        {
                            OrdEqQuantity = item.Value.Quantity,
                            OrdEqUnitPrice = unitPrice,
                            OrdEqSubTotal = subtotal,
                            // Fixed DateTime to DateOnly conversion
                            OrdEqStartDate = item.Value.StartDate.HasValue ? DateOnly.FromDateTime(item.Value.StartDate.Value) : null,
                            OrdEqEndDate = item.Value.EndDate.HasValue ? DateOnly.FromDateTime(item.Value.EndDate.Value) : null,
                            OrdId = order.OrdId,
                            EquId = equipmentId
                        };

                        _dbContext.Orderequipments.Add(orderEquipment);
                    }

                    // Create payment record - Fixed payment status logic
                    var payment = new Payment
                    {
                        PayMethod = model.PaymentMethod,
                        PayDate = DateTime.Now,
                        PayStatus = "Pending",
                        PayAmount = total,
                        PayTransactionId = model.PaymentMethod == "Credit Card" ? GenerateTransactionId() : null,
                        PayNotes = model.PaymentNotes,
                        OrdId = order.OrdId
                    };

                    _dbContext.Payments.Add(payment);
                    await _dbContext.SaveChangesAsync();

                    await transaction.CommitAsync();

                    // Clear cart after successful order
                    HttpContext.Session.Remove(CartSessionKey);

                    _logger.LogInformation("Order {OrderId} created successfully for user {UserId} with payment method {PaymentMethod}",
                        order.OrdId, userId, model.PaymentMethod);

                    TempData["Success"] = "Order placed successfully!";
                    return RedirectToAction("OrderConfirmation", new { orderId = order.OrdId });
                }
                catch (Exception)
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing checkout for user {UserId} with payment method {PaymentMethod}",
                    GetCurrentUserId(), model.PaymentMethod);
                TempData["Error"] = "An error occurred while processing your order. Please try again.";
                return RedirectToAction("ShowCheckout");
            }
        }

        [HttpGet]
        public async Task<IActionResult> OrderConfirmation(int orderId)
        {
            try
            {
                var userId = GetCurrentUserId();
                var order = await _dbContext.Orders
                    .Include(o => o.Orderequipments)
                        .ThenInclude(oe => oe.Equ) // Fixed: Use Equ instead of Equipment
                    .Include(o => o.Payments)
                    .FirstOrDefaultAsync(o => o.OrdId == orderId && o.CustomerId == userId);

                if (order == null)
                {
                    TempData["Error"] = "Order not found.";
                    return RedirectToAction("Index", "Home");
                }

                return View(order);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error displaying order confirmation for order {OrderId}", orderId);
                TempData["Error"] = "An error occurred while loading order confirmation";
                return RedirectToAction("Index", "Home");
            }
        }

        #region Private Methods

        private async Task<Address> SaveAddress(AddressModel addressModel, string? addressId, int userId)
        {
            if (addressId == "new" || string.IsNullOrEmpty(addressId))
            {
                var newAddress = new Address
                {
                    AddStreet = addressModel.Street,
                    AddCity = addressModel.City,
                    AddState = addressModel.State,
                    AddPostalCode = addressModel.PostalCode,
                    AddCountry = addressModel.Country,
                    UserId = userId,
                    AddIsDefault = addressModel.IsDefault ? (short)1 : (short)0
                };

                _dbContext.Addresses.Add(newAddress);
                await _dbContext.SaveChangesAsync();
                return newAddress;
            }

            if (int.TryParse(addressId, out int id))
            {
                var address = await _dbContext.Addresses.FindAsync(id);
                if (address != null && address.UserId == userId) // Security check
                {
                    address.AddStreet = addressModel.Street ?? address.AddStreet;
                    address.AddCity = addressModel.City ?? address.AddCity;
                    address.AddState = addressModel.State ?? address.AddState;
                    address.AddPostalCode = addressModel.PostalCode ?? address.AddPostalCode;
                    address.AddCountry = addressModel.Country ?? address.AddCountry;
                    address.AddIsDefault = addressModel.IsDefault ? (short)1 : address.AddIsDefault;

                    await _dbContext.SaveChangesAsync();
                    return address;
                }
            }

            // Fallback: create new address
            var fallbackAddress = new Address
            {
                AddStreet = addressModel.Street,
                AddCity = addressModel.City,
                AddState = addressModel.State,
                AddPostalCode = addressModel.PostalCode,
                AddCountry = addressModel.Country,
                UserId = userId,
                AddIsDefault = addressModel.IsDefault ? (short)1 : (short)0
            };

            _dbContext.Addresses.Add(fallbackAddress);
            await _dbContext.SaveChangesAsync();
            return fallbackAddress;
        }

        private Dictionary<string, CartItem> GetCart()
        {
            var cartJson = HttpContext.Session.GetString(CartSessionKey);
            if (string.IsNullOrEmpty(cartJson))
                return new Dictionary<string, CartItem>();

            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, CartItem>>(cartJson) ?? new Dictionary<string, CartItem>();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error deserializing cart from session");
                return new Dictionary<string, CartItem>();
            }
        }

        private void SaveCart(Dictionary<string, CartItem> cart)
        {
            try
            {
                var cartJson = JsonSerializer.Serialize(cart);
                HttpContext.Session.SetString(CartSessionKey, cartJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error saving cart to session");
                throw;
            }
        }

        private int GetCurrentUserId()
        {
            var userIdClaim = HttpContext.User.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int userId))
            {
                return userId;
            }

            _logger.LogWarning("User ID not found in claims");
            throw new UnauthorizedAccessException("User not authenticated");
        }

        private static string GenerateTransactionId()
        {
            return Guid.NewGuid().ToString("N")[..10].ToUpper();
        }

        #endregion
    }
}