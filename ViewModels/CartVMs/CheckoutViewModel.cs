using EquipLink.Models;
using System.ComponentModel.DataAnnotations;

namespace EquipLink.ViewModels.CartVMs
{
    public class CheckoutViewModel
    {
        public List<CartItemViewModel> CartItems { get; set; } = new();
        public decimal Total { get; set; }
        public List<Address> Addresses { get; set; } = new();
        public AddressModel BillingAddress { get; set; } = new();
        public AddressModel ShippingAddress { get; set; } = new();
        public string? BillingAddressSelect { get; set; }
        public string? ShippingAddressSelect { get; set; }
        public bool SameAsBilling { get; set; }
        [Required(ErrorMessage = "Payment method is required")]
        public string PaymentMethod { get; set; } = "Credit Card"; // Set default value
        [StringLength(500, ErrorMessage = "Payment notes cannot exceed 500 characters")]
        public string? PaymentNotes { get; set; }

        // Add credit card properties for the view
        public string? CardNumber { get; set; }
        public string? CardExpiry { get; set; }
        public string? CardCVC { get; set; }
    }
}
