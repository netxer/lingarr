using Lingarr.Core.Entities;

namespace Lingarr.Server.Interfaces.Services;

/// <summary>
/// Builds a compact media metadata context block (title, genres, series/episode or movie overview)
/// from Sonarr/Radarr so AI translators can preserve character names, tone, and grammatical gender.
/// </summary>
public interface IMediaMetadataContextService
{
    Task<string?> BuildMediaContextAsync(TranslationRequest request, CancellationToken cancellationToken = default);
}
