using System.ComponentModel.DataAnnotations;

namespace EquipLink.ViewModels.AuthVMs
{
    public class RegisterViewModel : IValidatableObject
    {
        [Required]
        [StringLength(100)]
        public string UserFname { get; set; }

        [Required]
        [StringLength(100)]
        public string UserLname { get; set; }

        [Required]
        [EmailAddress]
        public string UserEmail { get; set; }

        [StringLength(50)]
        public string UserPhone { get; set; }

        [Required]
        [StringLength(100, MinimumLength = 8)]
        public string UserPassword { get; set; }

        [Required]
        [Compare("UserPassword")]
        public string UserPasswordConfirmation { get; set; }

        [Required]
        public string UserType { get; set; }

        // Company fields - no data annotations here
        public string CoName { get; set; }
        public string CoEmail { get; set; }
        public string CoPhone { get; set; }
        public string CoTaxNumber { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (UserType == "Provider")
            {
                if (string.IsNullOrEmpty(CoName))
                    yield return new ValidationResult("Company Name is required", new[] { nameof(CoName) });

                if (string.IsNullOrEmpty(CoEmail))
                    yield return new ValidationResult("Company Email is required", new[] { nameof(CoEmail) });

                if (string.IsNullOrEmpty(CoPhone))
                    yield return new ValidationResult("Company Phone is required", new[] { nameof(CoPhone) });
            }
        }
    }
}