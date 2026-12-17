using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Rapt
{
	public readonly record struct AudioTrackInfo(int TrackIndex, string Language, string Codec, string DisplayName);

	public readonly record struct VideoStreamInfo(string Codec, string PixelFormat, string Profile);

	public readonly record struct MediaProbeResult(string ContainerFormat, VideoStreamInfo? Video, IReadOnlyList<AudioTrackInfo> AudioTracks, double DurationSeconds = 0);

	public static partial class SubtitleExtractor
	{
		private static readonly ConcurrentDictionary<string, MediaProbeResult> _mediaProbeCache = new(StringComparer.OrdinalIgnoreCase);

		private static readonly HashSet<string> NativeChromiumAudioCodecs = new(StringComparer.OrdinalIgnoreCase)
		{
			"aac",
			"mp3",
			"mp3float",
			"opus",
			"vorbis",
			"flac",
			"pcm_u8",
			"pcm_s16le",
			"pcm_s24le",
			"pcm_s32le",
			"pcm_f32le"
		};

		public static bool IsChromiumNativeAudioCodec(string? codec)
		{
			return !string.IsNullOrWhiteSpace(codec) && NativeChromiumAudioCodecs.Contains(codec);
		}
		public static async Task<List<KeyValuePair<int, string>>> ExtractAllSrtAsync(string mediaFilePath, CancellationToken cancellationToken = default)
		{
			var results = new List<KeyValuePair<int, string>>();
			// Extract embedded subtitle track (SubRip / ASS / Mov_Text) to raw SRT string in memory
			string? ffmpegExe = ResolveFfmpegPath();
			if (ffmpegExe == null)
			{
				Debug.WriteLine("[FFMPEG] ERROR: Executable not found in Assets, BaseDirectory, or system PATH.");
				return results;
			}
			Debug.WriteLine($"[FFMPEG] Initializing tool: {ffmpegExe}");

			for (int trackIndex = 0; trackIndex < 4; trackIndex++)
			{
				try
				{
					var psi = new ProcessStartInfo
					{
						FileName = ffmpegExe,
						RedirectStandardOutput = true,
						RedirectStandardError = true,
						UseShellExecute = false,
						CreateNoWindow = true,
						StandardOutputEncoding = Encoding.UTF8,
						StandardErrorEncoding = Encoding.UTF8
					};
					psi.ArgumentList.Add("-v");
					psi.ArgumentList.Add("error");
					psi.ArgumentList.Add("-nostdin");
					psi.ArgumentList.Add("-y");
					psi.ArgumentList.Add("-i");
					psi.ArgumentList.Add(mediaFilePath);
					psi.ArgumentList.Add("-vn");
					psi.ArgumentList.Add("-an");
					psi.ArgumentList.Add("-map");
					psi.ArgumentList.Add($"0:s:{trackIndex}");
					psi.ArgumentList.Add("-c:s");
					psi.ArgumentList.Add("webvtt");
					psi.ArgumentList.Add("-f");
					psi.ArgumentList.Add("webvtt");
					psi.ArgumentList.Add("-");

					using var proc = Process.Start(psi);
					if (proc == null)
					{
						Debug.WriteLine("[FFMPEG] FATAL: Process.Start() returned null.");
						return results;
					}

					using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
					timeoutCts.CancelAfter(TimeSpan.FromSeconds(30));

					var stdOutTask = proc.StandardOutput.ReadToEndAsync(timeoutCts.Token);
					var stdErrTask = proc.StandardError.ReadToEndAsync(timeoutCts.Token);

					try
					{
						await Task.WhenAll(stdOutTask, stdErrTask, proc.WaitForExitAsync(timeoutCts.Token));
					}
					catch (OperationCanceledException)
					{
						try { proc.Kill(entireProcessTree: true); } catch { }
						Debug.WriteLine("[FFMPEG] Process cancelled or timed out.");
						return results;
					}

					string srtOutput = await stdOutTask;
					string errOutput = await stdErrTask;

					Debug.WriteLine($"[FFMPEG] Process exited with code: {proc.ExitCode} for track {trackIndex}");

					if (proc.ExitCode != 0)
					{
						if (errOutput.Contains("matches no streams"))
						{
							Debug.WriteLine($"[FFMPEG] Track {trackIndex} does not exist. Halting extraction loop.");
							break;
						}
						else
						{
							Debug.WriteLine($"[FFMPEG] Track {trackIndex} failed (likely image-based format). Skipping. StdErr: {errOutput.Trim()}");
							continue;
						}
					}

					if (!string.IsNullOrWhiteSpace(srtOutput))
					{
						Debug.WriteLine($"[FFMPEG] Extraction successful on track {trackIndex}. Byte length: {srtOutput.Length}");
						results.Add(new KeyValuePair<int, string>(trackIndex, StripAssTags(srtOutput)));
					}
					else
					{
						Debug.WriteLine($"[FFMPEG] Standard Output empty for track {trackIndex}.");
					}
				}
				catch (Exception ex)
				{
					Debug.WriteLine($"[FFMPEG] EXCEPTION on track {trackIndex}: {ex.Message}");
				}
			}

			Debug.WriteLine($"[FFMPEG] Extraction complete. Found {results.Count} embedded text tracks.");
			return results;
		}

		public static string? ResolveFfmpegPath()
		{
			string[] candidates =
			[
				Path.Combine(AppContext.BaseDirectory, "Assets", "ffmpeg.exe"),
				Path.Combine(AppContext.BaseDirectory, "ffmpeg.exe"),
				Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WinGet", "Links", "ffmpeg.exe")
			];

			foreach (var path in candidates)
			{
				if (File.Exists(path)) return path;
			}

			// Check system PATH
			string? pathEnv = Environment.GetEnvironmentVariable("PATH");
			if (!string.IsNullOrEmpty(pathEnv))
			{
				foreach (var dir in pathEnv.Split(Path.PathSeparator))
				{
					try
					{
						string fullPath = Path.Combine(dir.Trim(), "ffmpeg.exe");
						if (File.Exists(fullPath)) return fullPath;
					}
					catch { }
				}
			}

			return null;
		}

		public static async Task<MediaProbeResult> ProbeMediaAsync(string mediaFilePath, CancellationToken cancellationToken = default)
		{
			string? cacheKey = null;
			try
			{
				var fi = new FileInfo(mediaFilePath);
				if (fi.Exists)
				{
					cacheKey = $"{fi.FullName}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}";
					if (_mediaProbeCache.TryGetValue(cacheKey, out var cached))
					{
						return cached;
					}
				}
			}
			catch { }

			var audioTracks = new List<AudioTrackInfo>();
			string containerFormat = string.Empty;
			VideoStreamInfo? videoInfo = null;
			double durationSeconds = 0;

			string? ffmpegExe = ResolveFfmpegPath();
			if (ffmpegExe == null) return new MediaProbeResult(containerFormat, videoInfo, audioTracks);

			var psi = new ProcessStartInfo
			{
				FileName = ffmpegExe,
				RedirectStandardError = true,
				UseShellExecute = false,
				CreateNoWindow = true,
				StandardErrorEncoding = Encoding.UTF8
			};
			psi.ArgumentList.Add("-hide_banner");
			psi.ArgumentList.Add("-nostdin");
			psi.ArgumentList.Add("-i");
			psi.ArgumentList.Add(mediaFilePath);

			try
			{
				using var proc = Process.Start(psi);
				if (proc == null) return new MediaProbeResult(containerFormat, videoInfo, audioTracks);

				using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
				timeoutCts.CancelAfter(TimeSpan.FromSeconds(10));

				string errOutput;
				try
				{
					var stdErrTask = proc.StandardError.ReadToEndAsync(timeoutCts.Token);
					await Task.WhenAll(stdErrTask, proc.WaitForExitAsync(timeoutCts.Token));
					errOutput = await stdErrTask;
				}
				catch (OperationCanceledException)
				{
					try { proc.Kill(entireProcessTree: true); } catch { }
					return new MediaProbeResult(containerFormat, videoInfo, audioTracks);
				}

				int audioIndex = 0;
				string[] lines = errOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
				foreach (var line in lines)
				{
					if (containerFormat.Length == 0 && line.StartsWith("Input #0,", StringComparison.Ordinal))
					{
						var fmtMatch = InputFormatRegex().Match(line);
						if (fmtMatch.Success)
						{
							containerFormat = fmtMatch.Groups["format"].Value.Trim();
						}
					}
					else if (durationSeconds <= 0 && line.Contains("Duration:", StringComparison.Ordinal))
					{
						var durMatch = DurationRegex().Match(line);
						if (durMatch.Success
							&& int.TryParse(durMatch.Groups["h"].Value, out int h)
							&& int.TryParse(durMatch.Groups["m"].Value, out int m)
							&& double.TryParse(durMatch.Groups["s"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double s))
						{
							durationSeconds = (h * 3600.0) + (m * 60.0) + s;
						}
					}
					else if (videoInfo == null && line.Contains(": Video:", StringComparison.Ordinal) && !line.Contains("(attached pic)", StringComparison.OrdinalIgnoreCase))
					{
						var vMatch = VideoStreamRegex().Match(line);
						if (vMatch.Success)
						{
							string codec = vMatch.Groups["codec"].Value.Trim();
							string profile = vMatch.Groups["profile"].Success ? vMatch.Groups["profile"].Value.Trim() : string.Empty;
							if (profile.Contains('/')) profile = string.Empty;
							string pixFmt = vMatch.Groups["pixfmt"].Success ? vMatch.Groups["pixfmt"].Value.Trim() : string.Empty;
							videoInfo = new VideoStreamInfo(codec, pixFmt, profile);
						}
					}
					else if (line.Contains(": Audio:", StringComparison.Ordinal))
					{
						var match = AudioStreamRegex().Match(line);
						string lang = match.Groups["lang"].Success ? match.Groups["lang"].Value : "und";
						string codec = match.Groups["codec"].Success ? match.Groups["codec"].Value : "unknown";

						audioTracks.Add(new AudioTrackInfo(audioIndex, lang, codec, $"Track {audioIndex + 1} ({lang}, {codec})"));
						audioIndex++;
					}
				}

				var result = new MediaProbeResult(containerFormat, videoInfo, audioTracks, durationSeconds);
				if (cacheKey != null && errOutput.Contains("Input #0", StringComparison.Ordinal))
				{
					_mediaProbeCache[cacheKey] = result;
				}
				return result;
			}
			catch { }
			return new MediaProbeResult(containerFormat, videoInfo, audioTracks);
		}

		public static async Task<IReadOnlyList<AudioTrackInfo>> GetAudioTracksAsync(string mediaFilePath, CancellationToken cancellationToken = default)
		{
			return (await ProbeMediaAsync(mediaFilePath, cancellationToken)).AudioTracks;
		}

		public static async Task<List<KeyValuePair<int, string>>> ExtractAudioTracksAsync(string mediaFilePath, CancellationToken cancellationToken = default)
		{
			var tracks = await GetAudioTracksAsync(mediaFilePath, cancellationToken);
			var results = new List<KeyValuePair<int, string>>(tracks.Count);
			foreach (var t in tracks)
			{
				results.Add(new KeyValuePair<int, string>(t.TrackIndex, t.DisplayName));
			}
			return results;
		}

		[GeneratedRegex(@"^Input #0,\s+(?<format>.+?),\s+from\s+'")]
		private static partial Regex InputFormatRegex();

		[GeneratedRegex(@"Duration:\s+(?<h>\d+):(?<m>\d{2}):(?<s>\d{2}(?:\.\d+)?)")]
		private static partial Regex DurationRegex();

		[GeneratedRegex(@"Stream #0:\d+(?:\[[^\]]+\])?(?:\([^)]+\))?: Video: (?<codec>[a-zA-Z0-9_-]+)(?:\s*\((?<profile>[^)]+)\))?(?:\s*\([^)]*\))*(?:,\s*(?<pixfmt>[a-zA-Z0-9_]+))?")]
		private static partial Regex VideoStreamRegex();

		[GeneratedRegex(@"Stream #0:\d+(?:\[[^\]]+\])?(?:\((?<lang>[^)]+)\))?: Audio: (?<codec>[a-zA-Z0-9_]+)")]
		private static partial Regex AudioStreamRegex();

		[GeneratedRegex(@"\{\\[^}]*\}")]
		private static partial Regex AssTagsRegex();

		[GeneratedRegex(@"<\/?font[^>]*>", RegexOptions.IgnoreCase)]
		private static partial Regex FontTagsRegex();

		// Clean any leftover ASS/SSA override tags like {\an8} and FFmpeg-generated <font> tags
		private static string StripAssTags(string input)
		{
			string cleanedAss = AssTagsRegex().Replace(input, string.Empty);
			return FontTagsRegex().Replace(cleanedAss, string.Empty);
		}
	}
}