using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Application.DTOS.RoleDtos
{
    public class UpdateRoleDto
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Rol adı zorunludur.")]
        [StringLength(100, MinimumLength = 2)]
        [Display(Name = "Rol Adı")]
        public string Name { get; set; } = string.Empty;

        // Geriye dönük DTO uyumluluğu: rol kodu ve legacy birimi değiştirilmez.
        public string? Code { get; set; }
        public int? UnitId { get; set; }

        [StringLength(500)]
        [Display(Name = "Açıklama")]
        public string? Description { get; set; }

        [Display(Name = "Aktif")]
        public bool IsActive { get; set; }
    }
}
