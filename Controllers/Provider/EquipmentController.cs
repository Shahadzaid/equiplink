using EquipLink.ApplicationDbContext;
using EquipLink.Helpers;
using EquipLink.Models;
using EquipLink.ViewModels.EquipmentVMs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EquipLink.Controllers.Provider
{

    [Authorize]
    [Route("Provider/[controller]")]
    public class EquipmentController : Controller
    {
        private readonly EquipmentDbContext _context;
        private readonly IFileUploadService _fileUploadService;

        public EquipmentController(EquipmentDbContext context, IFileUploadService fileUploadService)
        {
            _context = context;
            _fileUploadService = fileUploadService;
        }

        // GET: Provider/Equipment
        //[HttpGet]
        //public async Task<IActionResult> Index()
        //{
        //    var providerId = GetCurrentUserId();
        //    var equipments = await _context.Equipment
        //        .Include(e => e.Categ)
        //        .Where(e => e.ProviderId == providerId)
        //        .ToListAsync();

        //    // Load requests for modals
        //    var equipmentIds = equipments.Select(e => e.EquId).ToList();
        //    var requests = await _context.Requests
        //        .Where(r => r.UserId == providerId && equipmentIds.Contains(r.EquId))
        //        .OrderByDescending(r => r.ReqDate)
        //        .ToListAsync();

        //    ViewBag.Requests = requests.GroupBy(r => r.EquId)
        //        .ToDictionary(g => g.Key, g => g.ToList());

        //    //return View(equipments);
        //    return View("~/Views/Provider/Equipment/Index.cshtml", equipments);
        //}



        // GET: Provider/Equipment (Enhanced with search)
        [HttpGet]
        public async Task<IActionResult> Index(string searchTerm = "", int page = 1, int pageSize = 10)
        {
            var providerId = GetCurrentUserId();
            var query = _context.Equipment
                .Include(e => e.Categ)
                .Where(e => e.ProviderId == providerId);

            // Apply search filter
            if (!string.IsNullOrEmpty(searchTerm))
            {
                query = query.Where(e =>
                    e.EquName.Contains(searchTerm) ||
                    e.EquDescription.Contains(searchTerm) ||
                    e.Categ.CategType.Contains(searchTerm) ||
                    e.EquCondition.Contains(searchTerm)
                );
            }

            // Apply pagination
            var totalItems = await query.CountAsync();
            var equipments = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // Load requests for modals
            var equipmentIds = equipments.Select(e => e.EquId).ToList();
            var requests = await _context.Requests
                .Where(r => r.UserId == providerId && equipmentIds.Contains(r.EquId))
                .OrderByDescending(r => r.ReqDate)
                .ToListAsync();

            ViewBag.Requests = requests.GroupBy(r => r.EquId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Pass search and pagination data to view
            ViewBag.SearchTerm = searchTerm;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalItems = totalItems;
            ViewBag.TotalPages = (int)Math.Ceiling((double)totalItems / pageSize);

            return View("~/Views/Provider/Equipment/Index.cshtml", equipments);
        }


        // GET: Provider/Equipment/Create
        [HttpGet("Create")]
        public async Task<IActionResult> Create()
        {
            //var categories = await _context.Categories
            //    .Where(c => c.CategIsActive == 1)
            //    .ToListAsync();
            //ViewBag.Categories = new SelectList(categories, "CategId", "CategType");

            await LoadCategoriesForView();
            //return View(new EquipmentCreateViewModel());
            return View("~/Views/Provider/Equipment/Create.cshtml", new EquipmentCreateViewModel());
        }

        // POST: Provider/Equipment/Create
        [HttpPost("Create")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Store(EquipmentCreateViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await LoadCategoriesForView();
                return View("~/Views/Provider/Equipment/Create.cshtml", model);
            }

            try
            {

                // Validate image
                if (!IsValidImageFile(model.EquImage, out string errorMessage))
                {
                    ModelState.AddModelError("EquImage", errorMessage);
                    await LoadCategoriesForView();
                    return View("~/Views/Provider/Equipment/Create.cshtml", model);
                }


                if (model.EquImage == null || model.EquImage.Length == 0)
                {
                    ModelState.AddModelError("EquImage", "Image is required.");
                    await LoadCategoriesForView();
                    return View("~/Views/Provider/Equipment/Create.cshtml", model);
                }


                // Upload image
                var imagePath = await _fileUploadService.UploadFileAsync(model.EquImage);

                var equipment = new Equipment
                {
                    EquName = model.EquName,
                    EquDescription = model.EquDescription,
                    EquCondition = model.EquCondition,
                    EquAvailabilityStatus = model.EquAvailabilityStatus,
                    EquQuantity = model.EquQuantity,
                    EquPrice = model.EquPrice,
                    CategId = model.CategId,
                    ProviderId = GetCurrentUserId(),
                    EquCreatedDate = DateTime.Now,
                    EquIsActive = 1,
                    EquImage = imagePath,
                    EquType = model.EquType, //"rent" // Default value as per your schema
                };

                _context.Equipment.Add(equipment);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Equipment added successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", "An error occurred while saving the equipment.");
                await LoadCategoriesForView();
                //return View("Create", model);
                return View("~/Views/Provider/Equipment/Create.cshtml", model);
            }
        }

        // GET: Provider/Equipment/Edit/5
        [HttpGet("Edit/{id}")]
        public async Task<IActionResult> Edit(int id)
        {
            var providerId = GetCurrentUserId();
            var equipment = await _context.Equipment
                .Where(e => e.ProviderId == providerId && e.EquId == id)
                .FirstOrDefaultAsync();

            if (equipment == null)
            {
                return NotFound();
            }

            await LoadCategoriesForView(equipment.CategId);

            var model = new EquipmentEditViewModel
            {
                EquId = equipment.EquId,
                EquName = equipment.EquName,
                EquDescription = equipment.EquDescription,
                EquCondition = equipment.EquCondition,
                EquAvailabilityStatus = equipment.EquAvailabilityStatus,
                EquQuantity = equipment.EquQuantity,
                EquPrice = equipment.EquPrice,
                CategId = equipment.CategId,
                EquType = equipment.EquType,
                CurrentImagePath = equipment.EquImage
            };

            //return View(model);
            return View("~/Views/Provider/Equipment/Edit.cshtml", model);
        }

        // Update your Update method
        [HttpPost("Edit/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(int id, EquipmentEditViewModel model)
        {
            if (id != model.EquId)
            {
                return BadRequest();
            }

            var providerId = GetCurrentUserId();
            var equipment = await _context.Equipment
                .AsNoTracking()
                .Where(e => e.ProviderId == providerId && e.EquId == id)
                .FirstOrDefaultAsync();

            if (equipment == null)
            {
                return NotFound();
            }

            // Clear image validation if no new file
            if (model.EquImage == null || model.EquImage.Length == 0)
            {
                ModelState.Remove("EquImage");
            }

            if (!ModelState.IsValid)
            {
                await LoadCategoriesForView(model.CategId);
                model.CurrentImagePath = equipment.EquImage;
                return View("~/Views/Provider/Equipment/Edit.cshtml", model);
            }

            try
            {
                var updatedEquipment = new Equipment
                {
                    EquId = model.EquId,
                    EquName = model.EquName,
                    EquDescription = model.EquDescription,
                    EquCondition = model.EquCondition,
                    EquAvailabilityStatus = model.EquAvailabilityStatus,
                    EquQuantity = model.EquQuantity,
                    EquPrice = model.EquPrice,
                    CategId = model.CategId,
                    ProviderId = providerId,
                    EquCreatedDate = equipment.EquCreatedDate,
                    EquIsActive = equipment.EquIsActive,
                    EquImage = equipment.EquImage, // Keep existing image path
                    EquType = model.EquType
                };

                // Handle new image upload
                if (model.EquImage != null && model.EquImage.Length > 0)
                {
                    if (!IsValidImageFile(model.EquImage, out string errorMessage))
                    {
                        ModelState.AddModelError("EquImage", errorMessage);
                        await LoadCategoriesForView(model.CategId);
                        model.CurrentImagePath = equipment.EquImage;
                        return View("~/Views/Provider/Equipment/Edit.cshtml", model);
                    }

                    // Delete old image if it exists
                    if (!string.IsNullOrEmpty(equipment.EquImage))
                    {
                        await _fileUploadService.DeleteFileAsync(equipment.EquImage);
                    }

                    // Upload new image
                    var imagePath = await _fileUploadService.UploadFileAsync(model.EquImage);
                    updatedEquipment.EquImage = imagePath;
                }

                _context.Entry(updatedEquipment).State = EntityState.Modified;
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Equipment updated successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"An error occurred: {ex.Message}");
                await LoadCategoriesForView(model.CategId);
                model.CurrentImagePath = equipment.EquImage;
                return View("~/Views/Provider/Equipment/Edit.cshtml", model);
            }
        }

        private bool EquipmentExists(int id)
        {
            return _context.Equipment.Any(e => e.EquId == id);
        }

        // POST: Provider/Equipment/Delete/5
        [HttpPost("Delete/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Destroy(int id)
        {
            var providerId = GetCurrentUserId();
            var equipment = await _context.Equipment
                .Where(e => e.ProviderId == providerId && e.EquId == id)
                .FirstOrDefaultAsync();

            if (equipment == null)
            {
                return NotFound();
            }

            try
            {
                _context.Equipment.Remove(equipment);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Equipment deleted successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "An error occurred while deleting the equipment.";
                return RedirectToAction(nameof(Index));
            }
        }

        // GET: Provider/Equipment/Requests/5
        [HttpGet("Requests/{id}")]
        public async Task<IActionResult> GetRequests(int id)
        {
            var providerId = GetCurrentUserId();
            var equipment = await _context.Equipment
                .Where(e => e.ProviderId == providerId && e.EquId == id)
                .FirstOrDefaultAsync();

            if (equipment == null)
            {
                return NotFound();
            }

            var requests = await _context.Requests
                .Where(r => r.UserId == providerId &&
                           r.ReqDescription.StartsWith($"Equipment Approval Request for {equipment.EquName}"))
                .OrderByDescending(r => r.ReqDate)
                .ToListAsync();

            var viewModel = new EquipmentRequestsViewModel
            {
                Equipment = equipment,
                Requests = requests
            };

            //return View(viewModel);
            return View("~/Views/Provider/Equipment/Requests.cshtml", viewModel);
        }

        // POST: Provider/Equipment/StoreRequest/5
        [HttpPost("StoreRequest/{id}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StoreRequest(int id, RequestCreateViewModel model)
        {
            var providerId = GetCurrentUserId();
            var equipment = await _context.Equipment
                .Where(e => e.ProviderId == providerId && e.EquId == id)
                .FirstOrDefaultAsync();

            if (equipment == null)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Please provide a valid request description.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var request = new Request
                {
                    UserId = providerId,
                    EquId = equipment.EquId,
                    ReqDescription = $"Equipment Approval Request for {equipment.EquName}: {model.ReqDescription}",
                    ReqDate = DateOnly.FromDateTime(DateTime.Now),
                    ReqApprovalStatus = "Pending",
                    ReqAdminNotes = null
                };

                _context.Requests.Add(request);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Request submitted successfully.";
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = "An error occurred while submitting the request.";
                return RedirectToAction(nameof(Index));
            }
        }

        #region Private Helper Methods

        private int GetCurrentUserId()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(userIdClaim, out var userId) ? userId : 0;
        }

        private async Task LoadCategoriesForView(int? selectedCategoryId = null)
        {
            var categories = await _context.Categories
                .Where(c => c.CategIsActive == 1)
                .ToListAsync();

            ViewBag.Categories = new SelectList(categories, "CategId", "CategType", selectedCategoryId);
        }

        private bool IsValidImageFile(IFormFile file, out string errorMessage)
        {
            errorMessage = null;

            if (file == null || file.Length == 0)
            {
                errorMessage = "Please select an image file.";
                return false;
            }

            var allowedExtensions = new[] { ".jpeg", ".jpg", ".png", ".gif" };
            var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();

            if (!allowedExtensions.Contains(fileExtension))
            {
                errorMessage = "Only JPEG, PNG, JPG, and GIF files are allowed.";
                return false;
            }

            if (file.Length > 5 * 1024 * 1024) // 5MB limit
            {
                errorMessage = "File size cannot exceed 5MB.";
                return false;
            }

            // Check if it's actually an image
            try
            {
                using var stream = file.OpenReadStream();
                var buffer = new byte[4];
                stream.Read(buffer, 0, 4);

                // Check for common image file signatures
                var isImage = IsImageFile(buffer, fileExtension);
                if (!isImage)
                {
                    errorMessage = "The selected file is not a valid image.";
                    return false;
                }
            }
            catch
            {
                errorMessage = "Unable to process the selected file.";
                return false;
            }

            return true;
        }

        private bool IsImageFile(byte[] fileHeader, string extension)
        {
            return extension switch
            {
                ".jpg" or ".jpeg" => fileHeader[0] == 0xFF && fileHeader[1] == 0xD8,
                ".png" => fileHeader[0] == 0x89 && fileHeader[1] == 0x50 && fileHeader[2] == 0x4E && fileHeader[3] == 0x47,
                ".gif" => (fileHeader[0] == 0x47 && fileHeader[1] == 0x49 && fileHeader[2] == 0x46),
                _ => true // Allow other extensions to pass through
            };
        }

        #endregion

    }
}