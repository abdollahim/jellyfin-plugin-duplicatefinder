using System.Collections.Generic;
using Jellyfin.Plugin.DuplicateFinder.Model;

namespace Jellyfin.Plugin.DuplicateFinder.Services;

// Three separate scores, so quality, audio and subtitles can each be weighed by the user.
// The total is only for sorting. Points are listed in Reasons, prefixed by axis.
public static class Scoring
{
    public static void Apply(MediaVersion v, bool preferDubbed)
    {
        var reasons = new List<string>();

        // Quality: resolution tier first, then source and codec.
        var (tierPts, tierName) = Tier(v);
        var quality = tierPts;
        reasons.Add($"Quality: {tierName} (+{tierPts})");

        var sourcePts = v.Source switch
        {
            "Remux" => 5,
            "BluRay" => 4,
            "WEB-DL" => 3,
            "WEBRip" => 2,
            "HDTV" => 1,
            _ => 0
        };
        if (sourcePts > 0)
        {
            quality += sourcePts;
            reasons.Add($"Quality: {v.Source} (+{sourcePts})");
        }

        var codec = v.VideoCodec.ToLowerInvariant();
        var codecPts = codec is "hevc" or "h265" or "av1" ? 2 : codec == "h264" ? 1 : 0;
        if (codecPts > 0)
        {
            quality += codecPts;
            reasons.Add($"Quality: {v.VideoCodec} (+{codecPts})");
        }

        // Audio: dubbed follows the user's preference. Several audio tracks add a little.
        var audio = 0;
        if (v.IsDubbed && preferDubbed)
        {
            audio += 12;
            reasons.Add("Audio: dubbed (+12)");
        }
        else if (v.IsDubbed)
        {
            reasons.Add("Audio: dubbed, not preferred (0)");
        }

        if (v.AudioTracks >= 2)
        {
            audio += 2;
            reasons.Add($"Audio: {v.AudioTracks} audio tracks (+2)");
        }

        // Subtitles: built-in tracks can be switched off, so they are worth more than burned-in ones.
        var subs = 0;
        if (v.SubtitleTracks == 1)
        {
            subs += 4;
            reasons.Add("Subtitles: 1 built-in track (+4)");
        }
        else if (v.SubtitleTracks >= 2)
        {
            subs += 6;
            reasons.Add($"Subtitles: {v.SubtitleTracks} built-in tracks (+6)");
        }

        if (v.HasHardSub)
        {
            subs += 2;
            reasons.Add("Subtitles: burned-in, cannot be turned off (+2)");
        }

        v.QualityScore = quality;
        v.AudioScore = audio;
        v.SubtitleScore = subs;
        v.Score = quality + audio + subs;
        v.Reasons = reasons;
    }

    // Width is not reduced by letterboxing, so a 1080p film with black bars still counts as 1080p.
    private static (int points, string name) Tier(MediaVersion v)
    {
        var w = v.Width;
        var h = v.Height;
        if (w >= 3500 || (w == 0 && h >= 2000)) return (32, "2160p class");
        if (w >= 1800 || (w == 0 && h >= 1000)) return (30, "1080p class");
        if (w >= 1200 || (w == 0 && h >= 700)) return (28, "720p class");
        if (w >= 650 || (w == 0 && h >= 450)) return (12, "480p class");
        return (4, "below 480p");
    }
}
