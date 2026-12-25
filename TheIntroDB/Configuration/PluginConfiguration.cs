// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (C) 2026 TheIntroDB

using MediaBrowser.Model.Plugins;
using TheIntroDB.Services;

namespace TheIntroDB.Configuration
{
    /// <summary>
    /// Plugin configuration for TheIntroDB integration.
    /// </summary>
    public class PluginConfiguration : BasePluginConfiguration
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="PluginConfiguration"/> class.
        /// </summary>
        public PluginConfiguration()
        {
            SchemaVersion = 1;
            ApiKey = string.Empty;
            SelectedLibraryIds = string.Empty;
            SelectedShowIds = string.Empty;
            EnableIntro = true;
            EnableRecap = true;
            EnableCredits = true;
            EnablePreview = false;
            IgnoreMediaWithExistingSegments = true;
            EnableAnonymousUsageReporting = false;
            EnableFileLogging = false;
            EnableOnDemandFetch = false;
            ProtectExistingIntroMarkers = true;
            ProtectExistingCreditsMarkers = true;
            ReplaceExistingMarkers = false;
            MaxLookupsPerRun = 400;
            LegacyMarkerAdoptionVersion = 0;
        }

        public int SchemaVersion { get; set; }

        /// <summary>
        /// Gets or sets the optional API key for TheIntroDB (Bearer token).
        /// When set, your pending and accepted submissions are weighted higher.
        /// </summary>
        public string ApiKey { get; set; }

        /// <summary>
        /// Gets or sets the comma-separated list of library folder GUIDs to restrict scanning to.
        /// </summary>
        public string SelectedLibraryIds { get; set; }

        /// <summary>
        /// Gets or sets the comma-separated list of Series or Movie GUIDs to restrict scanning to.
        /// When a Series is included, all its episodes are scanned. Individual movies can also be selected.
        /// </summary>
        public string SelectedShowIds { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to provide intro segments from TheIntroDB.
        /// </summary>
        public bool EnableIntro { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to provide recap segments from TheIntroDB.
        /// </summary>
        public bool EnableRecap { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to provide credits (outro) segments from TheIntroDB.
        /// </summary>
        public bool EnableCredits { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to provide preview segments from TheIntroDB.
        /// </summary>
        public bool EnablePreview { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to skip API requests for media that already has segments.
        /// When enabled (default), items with existing segments are not refetched from TheIntroDB
        /// until <see cref="RefreshAfterDays"/> passed (0 = never).
        /// </summary>
        public bool IgnoreMediaWithExistingSegments { get; set; }

        /// <summary>
        /// Gets or sets after how many days this plugin's own segments of an item are fetched again,
        /// so corrected or newly accepted submissions arrive although
        /// <see cref="IgnoreMediaWithExistingSegments"/> is on. The interval is spread per item
        /// (75–125 %), so the items of one scan do not all fall due in the same later scan.
        /// 0 never refreshes them.
        /// </summary>
        public int RefreshAfterDays { get; set; } = 30;

        /// <summary>
        /// Gets or sets after how many days an item that recently aired is looked up again
        /// when TheIntroDB had no data for it. Segments for a new episode usually arrive in
        /// the days right after it airs, so waiting the full <see cref="NotFoundRetryPolicy.DefaultRetryDays"/>
        /// means the markers arrive after the episode was watched. 0 always waits the default.
        /// </summary>
        public int RecentEpisodeRetryDays { get; set; } = 2;

        /// <summary>
        /// Gets or sets a value indicating whether any existing intro marker protects the intro pair.
        /// </summary>
        public bool ProtectExistingIntroMarkers { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether an existing credits marker protects credits.
        /// </summary>
        public bool ProtectExistingCreditsMarkers { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether chapters with durable TheIntroDB ownership provenance may be replaced.
        /// Existing native, manual and third-party chapters are always preserved.
        /// </summary>
        public bool ReplaceExistingMarkers { get; set; }

        /// <summary>
        /// Gets or sets the maximum API lookups per scheduled run. Default 400.
        /// Zero means no lookups (scan effectively disabled).
        /// </summary>
        public int MaxLookupsPerRun { get; set; }

        /// <summary>
        /// Gets or sets the completed version of the one-time legacy marker adoption pass.
        /// 0 means the pass has not run yet; 1 means markers written by pre-token
        /// releases have been claimed into the ownership ledger (or there was nothing to claim).
        /// </summary>
        public int LegacyMarkerAdoptionVersion { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether anonymous usage reporting is enabled.
        /// </summary>
        public bool EnableAnonymousUsageReporting { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether plugin logs are written to a separate file
        /// instead of the main Emby log.
        /// </summary>
        public bool EnableFileLogging { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether to automatically fetch segments for newly added items and on playback start.
        /// </summary>
        public bool EnableOnDemandFetch { get; set; } = false;

        /// <summary>
        /// Gets or sets how often (in hours) the plugin checks items it has segments for
        /// and restores TheIntroDB markers that Emby may have overwritten (e.g. when Emby
        /// regenerates placeholder chapters for files without embedded chapters).
        /// 0 disables the automatic repair pass.
        /// </summary>
        public int MarkerRepairIntervalHours { get; set; } = 12;

        /// <summary>
        /// Gets or sets a value indicating whether to write chapter entries alongside
        /// native markers. When enabled (default), every segment type gets both a native
        /// marker (IntroStart/IntroEnd/CreditsStart) and a regular chapter entry with a
        /// descriptive name. When disabled, only native markers are written — Recaps and
        /// Previews have no native marker support in Emby and will be invisible without
        /// chapters.
        /// </summary>
        public bool EnableChapterCreation { get; set; } = true;
    }
}
