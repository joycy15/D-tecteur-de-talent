using FootTalent.Data;
using FootTalent.Models;
using Microsoft.EntityFrameworkCore;

namespace FootTalent.Services;

/// <summary>Notes privées : TOUJOURS filtrées par recruteur → un recruteur ne voit jamais les notes d'un autre.</summary>
public class NoteService(IDbContextFactory<AppDbContext> factory)
{
    public async Task<PrivateNote?> GetAsync(int recruiterId, int playerId)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.PrivateNotes.AsNoTracking()
            .FirstOrDefaultAsync(n => n.RecruiterId == recruiterId && n.PlayerId == playerId);
    }

    /// <summary>Enregistre la note ; un texte vide supprime la note.</summary>
    public async Task SaveAsync(int recruiterId, int playerId, string text)
    {
        text = (text ?? "").Trim();
        if (text.Length > 2000) text = text[..2000];

        await using var db = await factory.CreateDbContextAsync();
        var note = await db.PrivateNotes.FirstOrDefaultAsync(n => n.RecruiterId == recruiterId && n.PlayerId == playerId);

        if (text.Length == 0)
        {
            if (note != null) db.PrivateNotes.Remove(note);
        }
        else if (note == null)
        {
            if (!await db.Players.AnyAsync(p => p.Id == playerId)) return;
            db.PrivateNotes.Add(new PrivateNote { RecruiterId = recruiterId, PlayerId = playerId, Text = text });
        }
        else
        {
            note.Text = text;
            note.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync();
    }
}
