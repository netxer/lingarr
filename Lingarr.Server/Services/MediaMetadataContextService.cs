using System.Text;
using Lingarr.Core.Data;
using Lingarr.Core.Entities;
using Lingarr.Core.Enum;
using Lingarr.Server.Interfaces.Services;
using Lingarr.Server.Interfaces.Services.Integration;
using Microsoft.EntityFrameworkCore;

namespace Lingarr.Server.Services;

public class MediaMetadataContextService : IMediaMetadataContextService
{
    private readonly LingarrDbContext _dbContext;
    private readonly ISonarrService _sonarrService;
    private readonly IRadarrService _radarrService;
    private readonly ILogger<MediaMetadataContextService> _logger;

    public MediaMetadataContextService(
        LingarrDbContext dbContext,
        ISonarrService sonarrService,
        IRadarrService radarrService,
        ILogger<MediaMetadataContextService> logger)
    {
        _dbContext = dbContext;
        _sonarrService = sonarrService;
        _radarrService = radarrService;
        _logger = logger;
    }

    public async Task<string?> BuildMediaContextAsync(
        TranslationRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return request.MediaType switch
            {
                MediaType.Episode => await BuildEpisodeContextAsync(request, cancellationToken),
                MediaType.Movie => await BuildMovieContextAsync(request, cancellationToken),
                _ => FormatContext(request.Title, null, null, null)
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to build media metadata context for request {RequestId}; continuing without metadata.", request.Id);
            return FormatContext(request.Title, null, null, null);
        }
    }

    private async Task<string?> BuildEpisodeContextAsync(
        TranslationRequest request,
        CancellationToken cancellationToken)
    {
        string? title = request.Title;
        List<string>? genres = null;
        string? seriesOverview = null;
        string? episodeOverview = null;

        if (request.MediaId.HasValue)
        {
            var episode = await _dbContext.Episodes
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == request.MediaId.Value, cancellationToken);

            if (episode != null)
            {
                var season = await _dbContext.Seasons
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == episode.SeasonId, cancellationToken);
                var show = season != null
                    ? await _dbContext.Shows
                        .AsNoTracking()
                        .FirstOrDefaultAsync(s => s.Id == season.ShowId, cancellationToken)
                    : null;

                if (show != null && season != null)
                {
                    title = $"{show.Title} - S{season.SeasonNumber:D2}E{episode.EpisodeNumber:D2} - {episode.Title}";
                    try
                    {
                        var sonarrShow = await _sonarrService.GetShow(show.SonarrId);
                        seriesOverview = sonarrShow?.Overview;
                        genres = sonarrShow?.Genres;
                    }
                    catch (Exception ex)
                    {
                        _logger.LogDebug(ex, "Unable to fetch Sonarr show metadata for SonarrId {SonarrId}.", show.SonarrId);
                    }
                }

                try
                {
                    var sonarrEpisode = await _sonarrService.GetEpisode(episode.SonarrId);
                    episodeOverview = sonarrEpisode?.Overview;
                    if (string.IsNullOrWhiteSpace(seriesOverview))
                    {
                        seriesOverview = sonarrEpisode?.Show?.Overview;
                    }
                    if (genres is null or { Count: 0 })
                    {
                        genres = sonarrEpisode?.Show?.Genres;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Unable to fetch Sonarr episode metadata for SonarrId {SonarrId}.", episode.SonarrId);
                }

                _logger.LogInformation(
                    "Resolved episode metadata for request {RequestId}: title='{Title}', genres={GenreCount}, seriesOverviewLen={SeriesLen}, episodeOverviewLen={EpLen}",
                    request.Id,
                    title,
                    genres?.Count ?? 0,
                    seriesOverview?.Length ?? 0,
                    episodeOverview?.Length ?? 0);
            }
        }

        return FormatContext(title, genres, seriesOverview, episodeOverview);
    }

    private async Task<string?> BuildMovieContextAsync(
        TranslationRequest request,
        CancellationToken cancellationToken)
    {
        string? title = request.Title;
        List<string>? genres = null;
        string? movieOverview = null;

        if (request.MediaId.HasValue)
        {
            var movie = await _dbContext.Movies
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == request.MediaId.Value, cancellationToken);

            if (movie != null)
            {
                title = movie.Title;
                try
                {
                    var radarrMovie = await _radarrService.GetMovie(movie.RadarrId);
                    movieOverview = radarrMovie?.Overview;
                    genres = radarrMovie?.Genres;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Unable to fetch Radarr movie metadata for RadarrId {RadarrId}.", movie.RadarrId);
                }
            }
        }

        return FormatContext(title, genres, movieOverview, null, isMovie: true);
    }

    public static string? FormatContext(
        string? title,
        List<string>? genres,
        string? primaryOverview,
        string? episodeOverview,
        bool isMovie = false)
    {
        var hasTitle = !string.IsNullOrWhiteSpace(title);
        var cleanGenres = genres?.Where(g => !string.IsNullOrWhiteSpace(g)).Select(g => g.Trim()).ToList();
        var hasGenres = cleanGenres is { Count: > 0 };
        var hasPrimary = !string.IsNullOrWhiteSpace(primaryOverview);
        var hasEpisode = !string.IsNullOrWhiteSpace(episodeOverview);

        if (!hasTitle && !hasGenres && !hasPrimary && !hasEpisode)
        {
            return null;
        }

        var sb = new StringBuilder();
        sb.AppendLine("Media context (use this to keep character names, tone, and grammatical gender accurate):");
        if (hasTitle)
        {
            sb.AppendLine($"Title: {title!.Trim()}");
        }
        if (hasGenres)
        {
            sb.AppendLine($"Genres: {string.Join(", ", cleanGenres!)}");
        }
        if (hasPrimary)
        {
            sb.AppendLine($"{(isMovie ? "Overview" : "Series overview")}: {primaryOverview!.Trim()}");
        }
        if (hasEpisode)
        {
            sb.AppendLine($"Episode overview: {episodeOverview!.Trim()}");
        }

        return sb.ToString().TrimEnd();
    }
}
