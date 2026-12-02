using AutoMapper;
using MaintenanceManagement.Application.DTOS.RoleDtos;
using MaintenanceManagement.Application.Interfaces.Repositories;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;

namespace MaintenanceManagement.Application.Services
{
    // Mevcut IRoleService imzaları korunur; yeni rollerde organizasyon zorunlu değildir.
    public class RoleService : IRoleService
    {
        private readonly IRoleRepository _roleRepository;
        private readonly IMapper _mapper;

        public RoleService(IRoleRepository roleRepository, IMapper mapper)
        {
            _roleRepository = roleRepository;
            _mapper = mapper;
        }

        public async Task<IReadOnlyList<ResultRoleDto>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            var roles = await _roleRepository.GetAllWithDetailsAsync(cancellationToken);
            return _mapper.Map<List<ResultRoleDto>>(roles);
        }

        public async Task<GetByIdRoleDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            if (id <= 0) return null;
            var role = await _roleRepository.GetByIdWithDetailsAsync(id, cancellationToken);
            return role == null ? null : _mapper.Map<GetByIdRoleDto>(role);
        }

        // Geriye dönük uyumluluk: eski GetByUnit işlemi korunur.
        // Yeni sistemde birimin rolleri UserUnitRole üzerinden sorgulanmalıdır.
        public async Task<IReadOnlyList<ResultRoleDto>> GetByUnitAsync(int unitId, CancellationToken cancellationToken = default)
        {
            if (unitId <= 0) throw new ArgumentOutOfRangeException(nameof(unitId));
            var roles = await _roleRepository.GetByUnitAsync(unitId, cancellationToken);
            return _mapper.Map<List<ResultRoleDto>>(roles);
        }

        public async Task<int> CreateAsync(CreateRoleDto dto, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            var name = NormalizeName(dto.Name);
            var description = NormalizeDescription(dto.Description);
            var all = await _roleRepository.GetAllWithDetailsAsync(cancellationToken);
            if (all.Any(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Bu isimde bir rol zaten var.");

            // Önce SQL Server tarafından Id üretilir. Geçici kodu kullanıcı giremez.
            // İki veritabanı işleminin atomik olması istenirse IRoleRepository'ye
            // tek transaction içinde kod tamamlama metodu eklenmelidir.
            var role = new Role
            {
                Name = name,
                Description = description,
                UnitId = null,
                Code = "TMP-" + Guid.NewGuid().ToString("N")[..20],
                IsActive = dto.IsActive
            };
            var created = await _roleRepository.CreateAsync(role, cancellationToken);
            created.Code = $"ROL-{created.Id:D6}";
            if (all.Any(x => x.Id != created.Id && string.Equals(x.Code, created.Code, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Otomatik rol kodu mevcut bir kayıtla çakıştı. Kaydı kontrol edin.");
            var updated = await _roleRepository.UpdateAsync(created, cancellationToken);
            if (!updated) throw new InvalidOperationException("Rol oluşturuldu fakat otomatik kod tamamlanamadı.");
            return created.Id;
        }

        public async Task<bool> UpdateAsync(UpdateRoleDto dto, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(dto);
            if (dto.Id <= 0) throw new ArgumentException("Geçerli rol seçiniz.");
            var name = NormalizeName(dto.Name);
            var existing = await _roleRepository.GetByIdAsync(dto.Id, cancellationToken);
            if (existing == null) return false;
            var all = await _roleRepository.GetAllWithDetailsAsync(cancellationToken);
            if (all.Any(x => x.Id != dto.Id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Bu isimde başka bir rol var.");
            existing.Name = name;
            existing.Description = NormalizeDescription(dto.Description);
            existing.IsActive = dto.IsActive;
            // Code ve geçmiş UnitId kesinlikle değiştirilmez.
            return await _roleRepository.UpdateAsync(existing, cancellationToken);
        }

        public async Task<bool> ChangeStatusAsync(int id, bool isActive, CancellationToken cancellationToken = default)
        {
            if (id <= 0) return false;
            var role = await _roleRepository.GetByIdAsync(id, cancellationToken);
            if (role == null) return false;
            if (role.IsActive == isActive) return true;
            return await _roleRepository.ChangeStatusAsync(id, isActive, cancellationToken);
        }

        // IRoleService eski imzası korunur, yeni kod üretimi bu metodu kullanmaz.
        public async Task<bool> ExistsCodeAsync(int unitId, string code, int? excludedId = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(code)) throw new ArgumentException("Kod boş olamaz.", nameof(code));
            var all = await _roleRepository.GetAllWithDetailsAsync(cancellationToken);
            return all.Any(x => x.Id != excludedId && string.Equals(x.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static string NormalizeName(string? name)
        {
            var result = name?.Trim();
            if (string.IsNullOrWhiteSpace(result) || result.Length < 2 || result.Length > 100)
                throw new ArgumentException("Rol adı 2–100 karakter olmalıdır.");
            return result;
        }

        private static string? NormalizeDescription(string? text)
        {
            var result = text?.Trim();
            if (result?.Length > 500) throw new ArgumentException("Açıklama 500 karakteri geçemez.");
            return string.IsNullOrWhiteSpace(result) ? null : result;
        }
    }
}
