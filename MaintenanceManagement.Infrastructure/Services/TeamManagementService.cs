using MaintenanceManagement.Application.DTOs.TeamManagement;
using MaintenanceManagement.Application.Interfaces.Services;
using MaintenanceManagement.Domain.Entities;
using MaintenanceManagement.Domain.Enums;
using MaintenanceManagement.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace MaintenanceManagement.Infrastructure.Services;

public sealed class TeamManagementService : ITeamManagementService
{
    private readonly ApplicationDbContext _db;
    private readonly ITeamService _teams;
    public TeamManagementService(ApplicationDbContext db, ITeamService teams)
    {
        _db = db;
        _teams = teams;
    }

    public async Task<TeamManagementSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var units = await _db.Units.AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new TeamUnitRow { Id = x.Id, ParentUnitId = x.ParentUnitId, Name = x.Name, IsActive = x.IsActive,
                TeamCount = _db.Teams.Count(t => t.UnitId == x.Id) })
            .ToListAsync(ct);
        var teams = await _db.Teams.AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new TeamRow {
                Id = x.Id, UnitId = x.UnitId, Name = x.Name, Code = x.Code,
                Description = x.Description, IsActive = x.IsActive,
                MemberCount = _db.TeamMembers.Count(m => m.TeamId == x.Id && m.IsActive && m.LeftAt == null),
                OpenWorkOrderCount = _db.WorkOrders.Count(w => w.TeamId == x.Id && w.Status != WorkStatusEnum.Completed && w.Status != WorkStatusEnum.Cancelled)
            }).ToListAsync(ct);
        return new TeamManagementSnapshot { Units = units, Teams = teams };
    }

    public async Task<IReadOnlyList<TeamPersonRow>> GetPersonsAsync(int teamId, CancellationToken ct = default)
    {
        var team = await _db.Teams.AsNoTracking().FirstOrDefaultAsync(x => x.Id == teamId, ct)
            ?? throw new ValidationException("Takım bulunamadı.");
        // Birimdeki personel havuzu: ana birim veya aktif birim-rol görevi.
        // Çoklu birim görevleri için UserUnitRole.Role.UnitId kullanılır.
        var persons = await _db.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.PrimaryUnitId == team.UnitId ||
                _db.UserUnitRoles.Any(r => r.UserId == u.Id && r.IsActive && r.Role.IsActive && r.Role.UnitId == team.UnitId)))
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
            .Select(u => new TeamPersonRow { Id = u.Id, Name = u.FirstName + " " + u.LastName,
                HasSystemAccess = u.HasSystemAccess,
                InTeam = _db.TeamMembers.Any(m => m.TeamId == teamId && m.UserId == u.Id && m.IsActive && m.LeftAt == null),
                TeamMemberId = _db.TeamMembers.Where(m => m.TeamId == teamId && m.UserId == u.Id && m.IsActive && m.LeftAt == null)
                    .Select(m => (int?)m.Id).FirstOrDefault()
            }).ToListAsync(ct);
        // Birimdeki aktif görevi sonlandırılmış ama takımda hâlâ aktif kaydı bulunan
        // personelin de çıkarılabilmesi için havuza eklenmesi gerekir.
        var orphanMembers = await _db.TeamMembers.AsNoTracking()
            .Where(m => m.TeamId == teamId && m.IsActive && m.LeftAt == null && !persons.Select(p => p.Id).Contains(m.UserId))
            .Select(m => new TeamPersonRow { Id = m.UserId, Name = m.User.FirstName + " " + m.User.LastName,
                HasSystemAccess = m.User.HasSystemAccess, InTeam = true, TeamMemberId = m.Id })
            .ToListAsync(ct);
        return persons.Concat(orphanMembers).OrderBy(x => x.Name).ToList();
    }

    public async Task<int> SaveTeamAsync(SaveTeamCommand cmd, CancellationToken ct = default)
    {
        Validator.ValidateObject(cmd, new ValidationContext(cmd), true);
        var name = cmd.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
            throw new ValidationException("Takım adı zorunludur.");
        if (cmd.Id < 0)
            throw new ValidationException("Geçersiz takım kimliği.");

        var unit = await _db.Units.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == cmd.UnitId, ct);
        if (unit == null || !unit.IsActive)
            throw new ValidationException("Aktif bir organizasyon seçiniz.");
        if (await _db.Teams.AnyAsync(t => t.Id != cmd.Id &&
            t.UnitId == cmd.UnitId && t.Name == name, ct))
            throw new ValidationException("Bu organizasyonda aynı isimle bir takım zaten var.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        Team team;
        if (cmd.Id == 0)
        {
            // İlk kayıt için geçici, benzersiz kod. Kalıcı takım kodu
            // SQL kimliği alındıktan sonra TKM-000001 şeklinde üretilir.
            // Böylece eşzamanlı kayıtlar sayı çakışmasına neden olmaz.
            team = new Team
            {
                UnitId = cmd.UnitId,
                Name = name,
                Code = "TMP-" + Guid.NewGuid().ToString("N"),
                Description = string.IsNullOrWhiteSpace(cmd.Description)
                    ? null : cmd.Description.Trim(),
                IsActive = true
            };
            _db.Teams.Add(team);
            await _db.SaveChangesAsync(ct);
            team.Code = $"TKM-{team.Id:D6}";
            await _db.SaveChangesAsync(ct);
            if (!cmd.IsActive)
                await _teams.ChangeStatusAsync(team.Id, false, ct);
        }
        else
        {
            team = await _db.Teams.SingleOrDefaultAsync(t => t.Id == cmd.Id, ct)
                ?? throw new ValidationException("Düzenlenecek takım bulunamadı.");
            if (team.UnitId != cmd.UnitId)
                throw new ValidationException("Takımın organizasyonu değiştirilemez. Farklı birimde yeni takım oluşturun.");
            // Daha önce kaydedilmiş takım kodu değiştirilmez.
            team.Name = name;
            team.Description = string.IsNullOrWhiteSpace(cmd.Description)
                ? null : cmd.Description.Trim();
            await _db.SaveChangesAsync(ct);
            if (team.IsActive != cmd.IsActive)
                await _teams.ChangeStatusAsync(team.Id, cmd.IsActive, ct);
        }
        await tx.CommitAsync(ct);
        return team.Id;
    }

    public async Task SetStatusAsync(TeamStatusCommand cmd, CancellationToken ct = default)
    {
        var ok = await _teams.ChangeStatusAsync(cmd.TeamId, cmd.IsActive, ct);
        if (!ok) throw new ValidationException("Takım bulunamadı.");
    }

    public async Task AddMemberAsync(TeamMemberCommand cmd, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var team = await _db.Teams.SingleOrDefaultAsync(t => t.Id == cmd.TeamId, ct)
            ?? throw new ValidationException("Takım bulunamadı.");
        if (!team.IsActive) throw new ValidationException("Pasif takıma üye eklenemez.");
        var unitActive = await _db.Units.AnyAsync(u => u.Id == team.UnitId && u.IsActive, ct);
        if (!unitActive) throw new ValidationException("Takımın organizasyonu pasif.");
        var eligible = await _db.Users.AnyAsync(u => u.Id == cmd.UserId && u.IsActive && u.HasSystemAccess &&
            (u.PrimaryUnitId == team.UnitId ||
             _db.UserUnitRoles.Any(r => r.UserId == u.Id && r.IsActive && r.Role.IsActive && r.Role.UnitId == team.UnitId)), ct);
        if (!eligible) throw new ValidationException("Personel bu organizasyonda aktif görevli değil veya sistem erişimi yok.");
        var existing = await _db.TeamMembers.Where(m => m.TeamId == cmd.TeamId && m.UserId == cmd.UserId)
            .OrderByDescending(m => m.Id).FirstOrDefaultAsync(ct);
        if (existing == null)
            _db.TeamMembers.Add(new TeamMember { TeamId = cmd.TeamId, UserId = cmd.UserId,
                IsActive = true, JoinedAt = DateTime.UtcNow });
        else if (!existing.IsActive || existing.LeftAt.HasValue)
        {
            existing.IsActive = true; existing.LeftAt = null; existing.JoinedAt = DateTime.UtcNow;
        }
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task RemoveMemberAsync(TeamMemberCommand cmd, CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var member = await _db.TeamMembers
            .Where(m => m.TeamId == cmd.TeamId && m.UserId == cmd.UserId && m.IsActive && m.LeftAt == null)
            .FirstOrDefaultAsync(ct);
        if (member == null) throw new ValidationException("Aktif takım üyeliği bulunamadı.");
        // Devam eden iş emrinin atanmış personelini takımdan çıkarma; önce iş emri atamasını düzenlemek gerekir.
        bool hasAssignment = await _db.WorkOrderPersonnels.AnyAsync(p => p.TeamMemberId == member.Id && p.IsActive && p.ReleasedAt == null &&
            p.WorkOrder.Status != WorkStatusEnum.Completed && p.WorkOrder.Status != WorkStatusEnum.Cancelled, ct);
        if (hasAssignment) throw new ValidationException("Personelin açık iş emri ataması var. Önce iş emrindeki görevi sonlandırın.");
        member.IsActive = false; member.LeftAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
