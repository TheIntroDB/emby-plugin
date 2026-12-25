// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 TheIntroDB

using System;

namespace TheIntroDB.Services
{
    /// <summary>
    /// Decides how long a "TheIntroDB has no data for this item" answer is trusted
    /// before the item is looked up again.
    /// </summary>
    /// <remarks>
    /// One fixed wait is wrong in both directions. A back-catalogue item rarely gains
    /// segments, so re-asking it often only spends API budget. An episode that aired
    /// days ago usually has nothing yet — submissions for it arrive while people are
    /// still watching it — so holding it for the full default means the markers
    /// typically arrive after the episode was watched (issue #40). Recently aired
    /// items are therefore retried on a shorter, configurable schedule.
    /// </remarks>
    public static class NotFoundRetryPolicy
    {
        /// <summary>
        /// How long a no-data answer is trusted when the item did not air recently.
        /// <see cref="TheIntroDbNotFoundCache.DefaultTtl"/> derives from it.
        /// </summary>
        public const int DefaultRetryDays = 14;

        /// <summary>
        /// How long after its premiere date an item counts as recently aired.
        /// </summary>
        public const int RecentWindowDays = 14;

        /// <summary>
        /// The longest interval the setting may express, in days. A configured value is
        /// clamped to it: <see cref="TimeSpan.FromDays"/> overflows near 10.6 million
        /// days, and a no-data answer held for years is meaningless next to a refresh
        /// interval measured in weeks.
        /// </summary>
        public const int MaxRetryDays = 365;

        /// <summary>
        /// How long a no-data answer for the item is trusted.
        /// </summary>
        /// <param name="premiereDate">The item's premiere date, when known.</param>
        /// <param name="nowUtc">The current time.</param>
        /// <param name="recentRetryDays">
        /// The configured retry interval for recently aired items, clamped to
        /// <see cref="MaxRetryDays"/>; 0 (or less) always waits <see cref="DefaultRetryDays"/>.
        /// </param>
        /// <returns>The time the next lookup is held off for.</returns>
        public static TimeSpan RetryDelay(DateTimeOffset? premiereDate, DateTime nowUtc, int recentRetryDays)
        {
            if (recentRetryDays <= 0 || !premiereDate.HasValue)
            {
                return DefaultRetry();
            }

            // Clamped before conversion: TimeSpan.FromDays throws on a value near
            // int.MaxValue, and the throw would land in the middle of a scan.
            var days = recentRetryDays > MaxRetryDays ? MaxRetryDays : recentRetryDays;

            // Compared as instants: Emby keeps a premiere date with the server's offset,
            // so reading its wall clock as UTC would shift the age by hours.
            var airedUtc = premiereDate.Value.UtcDateTime;

            // Premiere in the future: the item has not aired, so no submission can
            // exist yet and a short retry only spends requests on a guaranteed miss.
            if (airedUtc > nowUtc)
            {
                return DefaultRetry();
            }

            if (nowUtc - airedUtc <= TimeSpan.FromDays(RecentWindowDays))
            {
                return TimeSpan.FromDays(days);
            }

            return DefaultRetry();
        }

        private static TimeSpan DefaultRetry() => TimeSpan.FromDays(DefaultRetryDays);
    }
}
