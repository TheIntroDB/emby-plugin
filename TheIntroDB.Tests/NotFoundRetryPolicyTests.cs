// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 TheIntroDB

using System;
using TheIntroDB.Configuration;
using TheIntroDB.Services;
using Xunit;

namespace TheIntroDB.Tests
{
    public class NotFoundRetryPolicyTests
    {
        [Fact]
        public void UnknownPremiereDateWaitsTheDefault()
        {
            // A movie or episode with no premiere date is treated like a back-catalogue
            // item: nothing about it says a submission is likely soon.
            Assert.Equal(
                TimeSpan.FromDays(NotFoundRetryPolicy.DefaultRetryDays),
                NotFoundRetryPolicy.RetryDelay(null, DateTime.UtcNow, 2));
        }

        [Fact]
        public void RecentlyAiredItemsAreRetriedSooner()
        {
            var now = DateTime.UtcNow;

            Assert.Equal(TimeSpan.FromDays(2), NotFoundRetryPolicy.RetryDelay(now.AddDays(-1), now, 2));
            Assert.Equal(TimeSpan.FromDays(2), NotFoundRetryPolicy.RetryDelay(now.AddHours(-3), now, 2));
        }

        [Theory]
        [InlineData(0, true)]
        [InlineData(6.999, true)]
        [InlineData(14, true)]     // exactly the window edge still counts as aired recently
        [InlineData(14.5, false)]
        [InlineData(90, false)]
        public void OnlyItemsInsideTheRecentWindowUseTheShortWait(double ageDays, bool isRecent)
        {
            var now = DateTime.UtcNow;

            var delay = NotFoundRetryPolicy.RetryDelay(now.AddDays(-ageDays), now, 2);

            Assert.Equal(TimeSpan.FromDays(isRecent ? 2 : NotFoundRetryPolicy.DefaultRetryDays), delay);
        }

        [Fact]
        public void FuturePremiereWaitsTheDefault()
        {
            // An announced but unaired item cannot have submissions yet, so a short
            // retry would only spend requests on a guaranteed miss.
            var now = DateTime.UtcNow;

            Assert.Equal(
                TimeSpan.FromDays(NotFoundRetryPolicy.DefaultRetryDays),
                NotFoundRetryPolicy.RetryDelay(now.AddDays(7), now, 2));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-5)]
        public void DisabledRecentRetryAlwaysWaitsTheDefault(int recentRetryDays)
        {
            var now = DateTime.UtcNow;

            Assert.Equal(
                TimeSpan.FromDays(NotFoundRetryPolicy.DefaultRetryDays),
                NotFoundRetryPolicy.RetryDelay(now.AddDays(-1), now, recentRetryDays));
        }

        [Theory]
        [InlineData(366)]
        [InlineData(100_000)]
        [InlineData(int.MaxValue)]
        public void IntervalIsClampedToTheMaximum(int configuredDays)
        {
            // TimeSpan.FromDays throws near int.MaxValue, and the throw would surface in the
            // middle of a scan instead of a lookup result.
            var now = DateTime.UtcNow;

            Assert.Equal(
                TimeSpan.FromDays(NotFoundRetryPolicy.MaxRetryDays),
                NotFoundRetryPolicy.RetryDelay(now.AddDays(-1), now, configuredDays));
        }

        [Fact]
        public void ConfiguredIntervalIsUsedAsGiven()
        {
            var now = DateTime.UtcNow;

            Assert.Equal(TimeSpan.FromDays(5), NotFoundRetryPolicy.RetryDelay(now.AddDays(-2), now, 5));
        }

        [Fact]
        public void PremiereDatesAreComparedAsInstants()
        {
            // Emby keeps a premiere date with the server's offset. A +07:00 wall clock of
            // "14 days ago" is really 14 days and 7 hours ago, which is past the window;
            // reading the wall clock as UTC would keep it in the recent tier forever.
            var now = DateTime.UtcNow;
            var pastTheWindow = new DateTimeOffset(
                new DateTime(now.AddDays(-NotFoundRetryPolicy.RecentWindowDays).Ticks, DateTimeKind.Unspecified),
                TimeSpan.FromHours(7));

            Assert.Equal(
                TimeSpan.FromDays(NotFoundRetryPolicy.DefaultRetryDays),
                NotFoundRetryPolicy.RetryDelay(pastTheWindow, now, 2));

            var insideTheWindow = new DateTimeOffset(
                new DateTime(now.AddDays(-13).Ticks, DateTimeKind.Unspecified),
                TimeSpan.FromHours(-7));

            Assert.Equal(TimeSpan.FromDays(2), NotFoundRetryPolicy.RetryDelay(insideTheWindow, now, 2));
        }

        [Fact]
        public void PolicyDefaultMatchesTheNotFoundCacheDefault()
        {
            // The cache default is the wait a caller with no premiere date gets; the two
            // constants drifting apart would silently change that for every item.
            Assert.Equal(
                TheIntroDbNotFoundCache.DefaultTtl,
                NotFoundRetryPolicy.RetryDelay(null, DateTime.UtcNow, 2));
        }

        [Fact]
        public void DefaultSettingRetriesRecentItemsAfterTwoDays()
        {
            var config = new PluginConfiguration();
            var now = DateTime.UtcNow;

            Assert.Equal(2, config.RecentEpisodeRetryDays);
            Assert.Equal(
                TimeSpan.FromDays(2),
                NotFoundRetryPolicy.RetryDelay(now.AddDays(-1), now, config.RecentEpisodeRetryDays));
        }
    }
}
