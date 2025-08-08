using System.ComponentModel.DataAnnotations;

namespace EquipLink.ViewModels.EquipmentVMs
{
    public class RequestCreateViewModel
    {
        [Required]
        [StringLength(1000)]
        [Display(Name = "Request Description")]
        public string ReqDescription { get; set; }
    }
}
