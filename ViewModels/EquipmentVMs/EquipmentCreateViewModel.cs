using System.ComponentModel.DataAnnotations;

namespace EquipLink.ViewModels.EquipmentVMs
{
    public class EquipmentCreateViewModel
    {
        [Required]
        [StringLength(100)]
        [Display(Name = "Equipment Name")]
        public string EquName { get; set; }

        [Display(Name = "Description")]
        public string EquDescription { get; set; }

        [Required]
        [Display(Name = "Condition")]
        public string EquCondition { get; set; } // New, Good, Fair, Poor

        [Required]
        [Display(Name = "Availability Status")]
        public string EquAvailabilityStatus { get; set; } // Available, Rented, Maintenance, Unavailable

        [Required]
        [Range(0, int.MaxValue, ErrorMessage = "Quantity must be a positive number")]
        [Display(Name = "Quantity")]
        public int EquQuantity { get; set; }

        [Required]
        [Range(0, double.MaxValue, ErrorMessage = "Price must be a positive number")]
        [Display(Name = "Price")]
        public decimal EquPrice { get; set; }

        [Required]
        [Display(Name = "Category")]
        public int CategId { get; set; }

        [Required]
        [Display(Name = "Equipment Image")]
        public IFormFile EquImage { get; set; }

        [Required]
        [Display(Name = "Equipment Type")]
        public string EquType { get; set; } = "rent"; // Default value as per your model
    }
}