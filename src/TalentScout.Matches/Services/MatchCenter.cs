using TalentScout.Matches.Contracts;

namespace TalentScout.Matches.Services;

/// <summary>In-memory match entry, search, player score and ranking operations.</summary>
public sealed class MatchCenter(MatchScoreCalculator? scoreCalculator = null)
{
    private readonly MatchScoreCalculator _scoreCalculator = scoreCalculator ?? new MatchScoreCalculator();
    private readonly Dictionary<Guid, PlayerMatch> _matches = [];

    public IReadOnlyCollection<PlayerMatch> Matches => _matches.Values
        .OrderByDescending(match => match.Date).ThenBy(match => match.Opponent, StringComparer.OrdinalIgnoreCase).ToArray();

    public PlayerMatch Record(PlayerMatch match)
    {
        Validate(match);
        if (_matches.ContainsKey(match.Id)) throw new MatchValidationException("Cet identifiant de match existe déjà.");
        _matches.Add(match.Id, match with { Opponent = match.Opponent.Trim(), Competition = match.Competition.Trim(), Notes = Normalize(match.Notes) });
        return _matches[match.Id];
    }

    public PlayerMatch Update(PlayerMatch match)
    {
        Validate(match);
        if (!_matches.ContainsKey(match.Id)) throw new KeyNotFoundException("Match introuvable.");
        _matches[match.Id] = match with { Opponent = match.Opponent.Trim(), Competition = match.Competition.Trim(), Notes = Normalize(match.Notes) };
        return _matches[match.Id];
    }

    public bool Delete(Guid matchId) => _matches.Remove(matchId);

    public IReadOnlyList<PlayerMatch> Search(MatchSearchFilter? filter = null)
    {
        filter ??= new MatchSearchFilter();
        if (filter.From is not null && filter.To is not null && filter.From > filter.To)
            throw new MatchValidationException("La date de début doit précéder la date de fin.");
        if (filter.MinimumGoals is < 0 || filter.MinimumRating is < 0 or > 10)
            throw new MatchValidationException("Les seuils de buts ou de note ne sont pas valides.");

        return Matches.Where(match =>
                (filter.PlayerId is null || match.PlayerId == filter.PlayerId)
                && (filter.From is null || match.Date >= filter.From)
                && (filter.To is null || match.Date <= filter.To)
                && (string.IsNullOrWhiteSpace(filter.Opponent) || match.Opponent.Contains(filter.Opponent.Trim(), StringComparison.OrdinalIgnoreCase))
                && (string.IsNullOrWhiteSpace(filter.Competition) || match.Competition.Contains(filter.Competition.Trim(), StringComparison.OrdinalIgnoreCase))
                && (filter.Result is null || match.Result == filter.Result)
                && (filter.MinimumGoals is null || match.Goals >= filter.MinimumGoals)
                && (filter.MinimumRating is null || match.RatingOutOfTen >= filter.MinimumRating))
            .ToArray();
    }

    public PlayerMatchScore GetPlayerScore(Guid playerId)
    {
        var matches = _matches.Values.Where(match => match.PlayerId == playerId).ToArray();
        var played = matches.Where(match => match.MinutesPlayed > 0).ToArray();
        return new PlayerMatchScore(playerId, matches.Length,
            played.Length == 0 ? 0 : Math.Round(played.Average(match => match.RatingOutOfTen), 1),
            _scoreCalculator.Calculate(matches), matches.Sum(match => match.Goals), matches.Sum(match => match.Assists),
            matches.Count(match => match.Result == MatchResult.Win), matches.Count(match => match.Result == MatchResult.Draw),
            matches.Count(match => match.Result == MatchResult.Loss));
    }

    public IReadOnlyList<RankedPlayer> RankPlayers(IReadOnlyDictionary<Guid, string> playerNames, string? search = null,
        string? competition = null, DateOnly? from = null, DateOnly? to = null, int minimumMatches = 1)
    {
        ArgumentNullException.ThrowIfNull(playerNames);
        if (minimumMatches < 1) throw new MatchValidationException("Le nombre minimum de matchs doit être positif.");
        var playerFilter = new MatchSearchFilter(From: from, To: to, Competition: competition);
        var eligibleIds = Search(playerFilter).Select(match => match.PlayerId).Distinct();
        var ranked = eligibleIds.Where(playerNames.ContainsKey)
            .Select(id => (Id: id, Name: playerNames[id], Score: GetScore(id, playerFilter)))
            .Where(item => item.Score.MatchCount >= minimumMatches
                && (string.IsNullOrWhiteSpace(search) || item.Name.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(item => item.Score.ScoreOutOfHundred)
            .ThenByDescending(item => item.Score.AverageRating)
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .Select((item, index) => new RankedPlayer(item.Id, item.Name, item.Score.ScoreOutOfHundred,
                item.Score.MatchCount, item.Score.AverageRating, item.Score.Goals, item.Score.Assists, index + 1)).ToArray();
        return ranked;
    }

    private PlayerMatchScore GetScore(Guid playerId, MatchSearchFilter filter)
    {
        var matches = Search(filter with { PlayerId = playerId });
        var played = matches.Where(match => match.MinutesPlayed > 0).ToArray();
        return new PlayerMatchScore(playerId, matches.Count,
            played.Length == 0 ? 0 : Math.Round(played.Average(match => match.RatingOutOfTen), 1),
            _scoreCalculator.Calculate(matches), matches.Sum(match => match.Goals), matches.Sum(match => match.Assists),
            matches.Count(match => match.Result == MatchResult.Win), matches.Count(match => match.Result == MatchResult.Draw),
            matches.Count(match => match.Result == MatchResult.Loss));
    }

    private static void Validate(PlayerMatch match)
    {
        ArgumentNullException.ThrowIfNull(match);
        if (match.Id == Guid.Empty || match.PlayerId == Guid.Empty) throw new MatchValidationException("Les identifiants du match et du joueur sont obligatoires.");
        if (string.IsNullOrWhiteSpace(match.Opponent) || string.IsNullOrWhiteSpace(match.Competition))
            throw new MatchValidationException("L'adversaire et la compétition sont obligatoires.");
        if (match.TeamGoals < 0 || match.OpponentGoals < 0 || match.MinutesPlayed is < 0 or > 130
            || match.Goals < 0 || match.Assists < 0 || match.KeyPasses < 0 || match.TacklesWon < 0
            || match.Interceptions < 0 || match.YellowCards is < 0 or > 2 || match.RedCards is < 0 or > 1)
            throw new MatchValidationException("Les statistiques du match contiennent une valeur impossible.");
        if (match.RatingOutOfTen is < 0 or > 10 || double.IsNaN(match.RatingOutOfTen) || double.IsInfinity(match.RatingOutOfTen))
            throw new MatchValidationException("La note doit être comprise entre 0 et 10.");
    }

    private static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
