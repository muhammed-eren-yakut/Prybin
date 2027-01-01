using Prybin.Core.Models;

namespace Prybin.Core.Services;

public static class MediaFilterService
{
    public static bool IsSmallIcon(MediaItem item, ExtractionOptions options)
    {
        if (item.Kind is not (MediaKind.Image or MediaKind.Vector))
        {
            return false;
        }

        if (item.SizeBytes > 0 && item.SizeBytes < options.MinSizeBytes)
        {
            return true;
        }

        if (item.Width > 0 && item.Height > 0 &&
            (item.Width < options.MinWidthPx || item.Height < options.MinHeightPx))
        {
            return true;
        }

        return false;
    }

    public static void ApplyFilters(IReadOnlyList<MediaItem> items, ExtractionOptions options)
    {
        DeduplicationService.MarkDuplicates(items);

        foreach (var item in items)
        {
            item.IsSmallIcon = IsSmallIcon(item, options);
            var hiddenBySmallIcon = options.SkipSmallIcons && item.IsSmallIcon;
            var hiddenByBackground = options.SkipBackgrounds && item.IsLikelyBackground;
            var hiddenByDuplicate = options.Deduplicate && item.IsDuplicate;
            item.IsSelected = !hiddenBySmallIcon && !hiddenByBackground && !hiddenByDuplicate;
        }
    }

    public static IReadOnlyList<MediaItem> GetVisibleItems(IReadOnlyList<MediaItem> items, ExtractionOptions options)
    {
        return items.Where(item =>
            (!options.SkipSmallIcons || !item.IsSmallIcon) &&
            (!options.SkipBackgrounds || !item.IsLikelyBackground) &&
            (!options.Deduplicate || !item.IsDuplicate))
            .ToList();
    }
}
