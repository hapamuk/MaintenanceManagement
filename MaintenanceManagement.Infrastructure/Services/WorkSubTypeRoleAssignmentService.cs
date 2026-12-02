using System.Data;
using MaintenanceManagement.Application.DTOs.WorkParameters;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace MaintenanceManagement.Infrastructure.Services;

/// <summary>İş alt türü - kurum genelindeki rol bağlantısı. İzin atamaz.</summary>
public sealed class WorkSubTypeRoleAssignmentService : IWorkSubTypeRoleAssignmentService
{
    private readonly ApplicationDbContext _db;
    public WorkSubTypeRoleAssignmentService(ApplicationDbContext db) => _db = db;

    public Task<List<GlobalRoleOptionRow>> GetActiveRolesAsync(CancellationToken ct = default) =>
        _db.Roles.AsNoTracking().Where(x => x.IsActive)
            .OrderBy(x => x.Name)
            .Select(x => new GlobalRoleOptionRow { Id = x.Id, Name = x.Name, Code = x.Code })
            .ToListAsync(ct);

    public Task<List<SavedWorkRoleAssignmentRow>> GetSavedAsync(CancellationToken ct = default) =>
        _db.Set<WorkSubTypeRoleAssignment>().AsNoTracking()
            .OrderBy(x => x.WorkSubType.WorkType.Name).ThenBy(x => x.WorkSubType.Name)
            .ThenBy(x => x.Role.Name)
            .Select(x => new SavedWorkRoleAssignmentRow
            {
                Id = x.Id,
                WorkSubTypeId = x.WorkSubTypeId,
                RoleId = x.RoleId,
                WorkTypeName = x.WorkSubType.WorkType.Name,
                SubTypeName = x.WorkSubType.Name,
                RoleName = x.Role.Name,
                IsActive = x.IsActive
            }).ToListAsync(ct);

    public async Task<int> SaveAsync(SaveWorkRoleAssignmentsDto dto, CancellationToken ct = default)
    {
        var roleIds = dto.RoleIds?.Distinct().ToArray() ?? Array.Empty<int>();
        if (dto.WorkSubTypeId <= 0 || roleIds.Length == 0 || roleIds.Any(x => x <= 0))
            throw new InvalidOperationException("İş alt türünü ve en az bir rolü seçiniz.");
        if (!await _db.WorkSubTypes.AsNoTracking().AnyAsync(x => x.Id == dto.WorkSubTypeId && x.IsActive && x.WorkType.IsActive, ct))
            throw new InvalidOperationException("İş alt türü ve bağlı olduğu iş türü aktif olmalıdır.");
        if (await _db.Roles.CountAsync(x => roleIds.Contains(x.Id) && x.IsActive, ct) != roleIds.Length)
            throw new InvalidOperationException("Seçilen rollerin tamamı aktif olmalıdır.");

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var links = await _db.Set<WorkSubTypeRoleAssignment>()
            .Where(x => x.WorkSubTypeId == dto.WorkSubTypeId && roleIds.Contains(x.RoleId)).ToListAsync(ct);
        int changed = 0;
        foreach (var roleId in roleIds)
        {
            var current = links.FirstOrDefault(x => x.RoleId == roleId);
            if (current == null)
            {
                _db.Set<WorkSubTypeRoleAssignment>().Add(new WorkSubTypeRoleAssignment
                {
                    WorkSubTypeId = dto.WorkSubTypeId, RoleId = roleId, IsActive = true
                });
                changed++;
            }
            else if (!current.IsActive) { current.IsActive = true; changed++; }
        }
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return changed;
    }

    public async Task ChangeStatusAsync(int id, bool isActive, CancellationToken ct = default)
    {
        var link = await _db.Set<WorkSubTypeRoleAssignment>().SingleOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("Rol bağlantısı bulunamadı.");
        if (isActive && !await _db.Roles.AnyAsync(x => x.Id == link.RoleId && x.IsActive, ct))
            throw new InvalidOperationException("Pasif rolün bağlantısı aktifleştirilemez.");
        if (isActive && !await _db.WorkSubTypes.AnyAsync(x => x.Id == link.WorkSubTypeId && x.IsActive && x.WorkType.IsActive, ct))
            throw new InvalidOperationException("Pasif iş alt türüne rol bağlanamaz.");
        link.IsActive = isActive;
        await _db.SaveChangesAsync(ct);
    }
}
