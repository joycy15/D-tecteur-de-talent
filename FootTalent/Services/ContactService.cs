using FootTalent.Data;
using FootTalent.Models;
using Microsoft.EntityFrameworkCore;

namespace FootTalent.Services;

public class ContactService(IDbContextFactory<AppDbContext> factory)
{
    public async Task<(bool Ok, string Message)> RequestAsync(int recruiterId, int playerId, string message)
    {
        message = (message ?? "").Trim();
        if (message.Length > 500) message = message[..500];

        await using var db = await factory.CreateDbContextAsync();

        var recruiter = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == recruiterId);
        if (recruiter == null || (recruiter.Role != AppRoles.Recruteur && recruiter.Role != AppRoles.Admin))
            return (false, "Seuls les recruteurs et les administrateurs peuvent demander un contact.");
        if (recruiter.Role == AppRoles.Recruteur && !recruiter.IsValidated)
            return (false, "Ton compte recruteur n'a pas encore été validé par l'administrateur.");
        if (!await db.Players.AnyAsync(p => p.Id == playerId))
            return (false, "Joueur introuvable.");

        var pending = await db.ContactRequests.AnyAsync(c =>
            c.RecruiterId == recruiterId && c.PlayerId == playerId && c.Status == ContactStatus.Pending);
        if (pending)
            return (false, "Tu as déjà une demande en attente pour ce joueur.");

        db.ContactRequests.Add(new ContactRequest { RecruiterId = recruiterId, PlayerId = playerId, Message = message });
        await db.SaveChangesAsync();
        return (true, "Demande envoyée.");
    }

    public async Task<List<ContactRequest>> ListForRecruiterAsync(int recruiterId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.ContactRequests.AsNoTracking()
            .Include(c => c.Player)
            .Where(c => c.RecruiterId == recruiterId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();
    }

    public async Task<List<ContactRequest>> ListForPlayerAsync(int playerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.ContactRequests.AsNoTracking()
            .Include(c => c.Recruiter)
            .Where(c => c.PlayerId == playerId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();
    }

    /// <summary>Le joueur accepte ou refuse une demande qui le concerne.</summary>
    public async Task<bool> RespondAsync(int requestId, int playerId, bool accept)
    {
        await using var db = await factory.CreateDbContextAsync();
        var req = await db.ContactRequests.FirstOrDefaultAsync(c => c.Id == requestId && c.PlayerId == playerId);
        if (req == null || req.Status != ContactStatus.Pending) return false;
        req.Status = accept ? ContactStatus.Accepted : ContactStatus.Refused;
        await db.SaveChangesAsync();
        return true;
    }
}
