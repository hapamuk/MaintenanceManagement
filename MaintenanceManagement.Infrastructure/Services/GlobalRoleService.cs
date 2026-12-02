using System.Data;
using MaintenanceManagement.Application.DTOs.GlobalRoles;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

public sealed class GlobalRoleService : IGlobalRoleService
{
    private readonly ApplicationDbContext _db;
    public GlobalRoleService(ApplicationDbContext db) => _db = db;

    public Task<List<GlobalRoleListItem>> ListAsync(CancellationToken ct = default) =>
        _db.Roles.AsNoTracking().OrderBy(x => x.Name)
            .Select(x => new GlobalRoleListItem { Id=x.Id, Code=x.Code, Name=x.Name, Description=x.Description, IsActive=x.IsActive })
            .ToListAsync(ct);

    public Task<GlobalRoleListItem?> FindAsync(int id, CancellationToken ct = default) =>
        _db.Roles.AsNoTracking().Where(x => x.Id==id)
            .Select(x => new GlobalRoleListItem { Id=x.Id, Code=x.Code, Name=x.Name, Description=x.Description, IsActive=x.IsActive })
            .FirstOrDefaultAsync(ct);

    public async Task<int> CreateAsync(SaveGlobalRoleDto dto, CancellationToken ct = default)
    {
        var name = dto.Name?.Trim() ?? "";
        if (name.Length < 2) throw new InvalidOperationException("Rol adı en az iki karakter olmalıdır.");
        if (await _db.Roles.AnyAsync(x => x.Name == name, ct)) throw new InvalidOperationException("Bu isimde rol zaten tanımlı.");
        // Id kimlik değeri SQL Server tarafından atanır. Kullanıcı rol kodu girmez.
        // Kod ataması aynı transaction içerisinde Id üretildikten sonra yapılır.
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var role = new Role
        {
            Name = name,
            Description = dto.Description?.Trim(),
            Code = "T" + Guid.NewGuid().ToString("N")[..12],
            IsActive = dto.IsActive,
            UnitId = null // Role.UnitId ve Role.Unit nullable olarak dönüştürülmeli.
        };
        _db.Roles.Add(role);
        await _db.SaveChangesAsync(ct);
        role.Code = $"ROL-{role.Id:D6}";
        if (await _db.Roles.AnyAsync(x => x.Code == role.Code && x.Id != role.Id, ct))
            throw new InvalidOperationException("Üretilen rol kodu zaten kullanılıyor.");
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return role.Id;
    }

    public async Task UpdateAsync(SaveGlobalRoleDto dto, CancellationToken ct = default)
    {
        var role = await _db.Roles.FirstOrDefaultAsync(x => x.Id == dto.Id, ct)
            ?? throw new InvalidOperationException("Rol bulunamadı.");
        var name = dto.Name?.Trim() ?? "";
        if (name.Length < 2) throw new InvalidOperationException("Rol adı en az iki karakter olmalıdır.");
        if (await _db.Roles.AnyAsync(x => x.Id != dto.Id && x.Name == name, ct))
            throw new InvalidOperationException("Bu isimde farklı bir rol zaten var.");
        role.Name = name;
        role.Description = dto.Description?.Trim();
        role.IsActive = dto.IsActive;
        // Eski rollerin kodları ve ID'leri değişmez.
        await _db.SaveChangesAsync(ct);
    }

    public async Task SetActiveAsync(int id, bool active, CancellationToken ct = default)
    {
        var role = await _db.Roles.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("Rol bulunamadı.");
        role.IsActive = active;
        await _db.SaveChangesAsync(ct);
    }
}
