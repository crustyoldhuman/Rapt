using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.Web.WebView2.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.UI;

namespace Rapt
{
	[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763.0")]
	public sealed partial class MainWindow : Window
	{
		private readonly List<string> _pendingFilePaths = [];
		private bool _isPageReady = false;
		private CancellationTokenSource? _subtitleCts;
		private readonly Dictionary<string, string> _fileMap = new(StringComparer.OrdinalIgnoreCase);
		private static readonly string _appDataRoot = GetAppDataRoot();
		private readonly string _playlistFile = Path.Combine(_appDataRoot, "playlist.json");
		private readonly SemaphoreSlim _playlistSaveLock = new(1, 1);
		private readonly string _accentFile = Path.Combine(_appDataRoot, "accent.json");
		private readonly SemaphoreSlim _accentSaveLock = new(1, 1);
		private readonly IntPtr _hwnd;
		private readonly string _audioCacheDir = Path.Combine(_appDataRoot, "AudioCache");

		private static string GetAppDataRoot()
		{
			try
			{
				return Windows.Storage.ApplicationData.Current.LocalFolder.Path;
			}
			catch
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rapt");
			}
		}
		private const long AudioCacheMaxBytes = 512L * 1024 * 1024;
		private readonly ConcurrentDictionary<string, SemaphoreSlim> _audioTranscodeLocks = new(StringComparer.OrdinalIgnoreCase);
		private readonly CancellationTokenSource _shutdownCts = new();
		private readonly object _activeTranscodeLock = new();
		private CancellationTokenSource? _activeTranscodeCts;
		private string? _activeTranscodeKey;
		private string? _activeTranscodeSourcePath;

		[GeneratedRegex(@"track=(\d+)")]
		private static partial Regex TrackQueryRegex();

		[GeneratedRegex(@"^(?<h>\d+):(?<m>\d{2}):(?<s>\d{2}(?:\.\d+)?)$")]
		private static partial Regex FfmpegOutTimeRegex();

		[System.Runtime.InteropServices.LibraryImport("user32.dll")]
		[return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
		private static partial bool GetCursorPos(out POINT lpPoint);

		[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
		public struct POINT { public int X; public int Y; }

		[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
		private struct MARGINS
		{
			public int cxLeftWidth;
			public int cxRightWidth;
			public int cyTopHeight;
			public int cyBottomHeight;
		}

		[System.Runtime.InteropServices.LibraryImport("dwmapi.dll")]
		private static partial int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

		[System.Runtime.InteropServices.LibraryImport("dwmapi.dll")]
		private static partial int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS pMarInset);

		[System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetWindowLongW")]
		private static partial int GetWindowLong32(IntPtr hWnd, int nIndex);

		[System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
		private static partial IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

		[System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SetWindowLongW")]
		private static partial int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

		[System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
		private static partial IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

		[System.Runtime.InteropServices.LibraryImport("user32.dll")]
		[return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
		private static partial bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

		private static nint GetWindowLongPtr(IntPtr hWnd, int nIndex)
			=> IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : GetWindowLong32(hWnd, nIndex);

		private static nint SetWindowLongPtr(IntPtr hWnd, int nIndex, nint dwNewLong)
			=> IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : SetWindowLong32(hWnd, nIndex, (int)dwNewLong);

		[System.Runtime.InteropServices.LibraryImport("kernel32.dll")]
		private static partial uint SetThreadExecutionState(uint esFlags);

		private const uint ES_CONTINUOUS = 0x80000000;
		private const uint ES_SYSTEM_REQUIRED = 0x00000001;
		private const uint ES_DISPLAY_REQUIRED = 0x00000002;
		private bool _isWakeLockActive = false;

		private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
		private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
		private const int DWMWA_BORDER_COLOR = 34;
		private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
		private const int DWMWCP_DEFAULT = 0;
		private const int DWMWCP_DONOTROUND = 1;
		private const int DWMSBT_NONE = 1;
		private const int DWMWA_COLOR_NONE = unchecked((int)0xFFFFFFFE);

		private const int GWL_STYLE = -16;
		private const int GWL_EXSTYLE = -20;
		private const int WS_BORDER = 0x00800000;
		private const int WS_DLGFRAME = 0x00400000;
		private const int WS_CAPTION = 0x00C00000;
		private const int WS_THICKFRAME = 0x00040000;
		private const int WS_EX_DLGMODALFRAME = 0x00000001;
		private const int WS_EX_WINDOWEDGE = 0x00000100;
		private const int WS_EX_CLIENTEDGE = 0x00000200;
		private const uint SWP_NOSIZE = 0x0001;
		private const uint SWP_NOMOVE = 0x0002;
		private const uint SWP_NOZORDER = 0x0004;
		private const uint SWP_NOACTIVATE = 0x0010;
		private const uint SWP_FRAMECHANGED = 0x0020;

		private Color _currentAccentColor = Color.FromArgb(255, 85, 255, 0);
		private Color _currentBorderColor = Color.FromArgb(255, 17, 34, 17);

		private bool _isMiniPlayer = false;
		private double _miniAspectRatio = 16.0 / 9.0;
		private bool _isMiniDragging = false;
		private POINT _miniDragStartCursor;
		private PointInt32 _miniDragStartWindowPos;
		private string? _miniResizeEdge;
		private POINT _miniResizeStartCursor;
		private PointInt32 _miniResizeStartPos;
		private SizeInt32 _miniResizeStartSize;
		private nint _savedWinStyle;
		private nint _savedWinExStyle;
		private bool _hasSavedWinStyles = false;
		private PointInt32 _savedWindowPos;
		private SizeInt32 _savedWindowSize;
		private OverlappedPresenterState _savedPresenterState = OverlappedPresenterState.Restored;
		private bool _hasSavedWindowBounds = false;

		private bool _isNativeCursorHidden = false;
		private DateTime _cursorHideTime = DateTime.MinValue;
		private POINT _hidePosition;
		private DateTime _lastDragOverMsgTime = DateTime.MinValue;

		public MainWindow()
		{
			this.InitializeComponent();

			string iconPath = Path.Combine(AppContext.BaseDirectory, "RaptIcon.ico");
			if (File.Exists(iconPath))
			{
				this.AppWindow.SetIcon(iconPath);
				AppIconImage.Source = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(iconPath));
			}

			_hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);

			this.SystemBackdrop = new MicaBackdrop();

			// Apply DWM attributes AFTER initializing the SystemBackdrop so WinUI's compositor doesn't immediately overwrite them
			int isDarkMode = 1;
			DwmSetWindowAttribute(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref isDarkMode, 4);

			LoadSavedAccentColor();
			ConfigureCustomTitleBar();

			PlayerWebView.AllowDrop = true;
			PlayerWebView.DragEnter += PlayerWebView_DragEnter;
			PlayerWebView.DragOver += PlayerWebView_DragOver;
			PlayerWebView.Drop += PlayerWebView_Drop;

			DragOverlay.DragLeave += DragOverlay_DragLeave;
			DragOverlay.DragOver += PlayerWebView_DragOver;
			DragOverlay.Drop += PlayerWebView_Drop;

			DragOverlay.PointerMoved += WakeCursor;
			DragOverlay.PointerPressed += WakeCursor;
			DragOverlay.PointerWheelChanged += WakeCursor;
			AppTitleBar.PointerEntered += WakeCursor;
			this.Closed += (s, e) =>
			{
				SetWakeLock(false);
				_shutdownCts.Cancel();
			};

			InitializeWebViewAsync();
		}

		private void PlayerWebView_DragEnter(object sender, Microsoft.UI.Xaml.DragEventArgs e)
		{
			DragOverlay.Visibility = Visibility.Visible;
			_lastDragOverMsgTime = DateTime.MinValue;
			if (PlayerWebView.CoreWebView2 != null)
				SendBridgeMessage("{\"type\":\"DRAG_ENTER\"}");
		}

		private void DragOverlay_DragLeave(object sender, Microsoft.UI.Xaml.DragEventArgs e)
		{
			DragOverlay.Visibility = Visibility.Collapsed;
			if (PlayerWebView.CoreWebView2 != null)
				SendBridgeMessage("{\"type\":\"DRAG_LEAVE\"}");
		}

		private void PlayerWebView_DragOver(object sender, Microsoft.UI.Xaml.DragEventArgs e)
		{
			e.AcceptedOperation = DataPackageOperation.Copy;
			e.DragUIOverride.Caption = "Play media";
			e.DragUIOverride.IsCaptionVisible = true;
			e.DragUIOverride.IsContentVisible = true;
			e.DragUIOverride.IsGlyphVisible = true;
			e.Handled = true;

			if (PlayerWebView.CoreWebView2 != null && e.DataView.Contains(StandardDataFormats.StorageItems))
			{
				var now = DateTime.UtcNow;
				if ((now - _lastDragOverMsgTime).TotalMilliseconds >= 30)
				{
					_lastDragOverMsgTime = now;
					var pos = e.GetPosition(PlayerWebView);
					SendBridgeMessage(new JsonObject
					{
						["type"] = "DRAG_OVER",
						["x"] = pos.X,
						["y"] = pos.Y
					}.ToJsonString());
				}
			}
		}

		private async void PlayerWebView_Drop(object sender, Microsoft.UI.Xaml.DragEventArgs e)
		{
			var deferral = e.GetDeferral();
			var dropPos = e.GetPosition(PlayerWebView);
			var droppedFiles = new JsonArray();

			try
			{
				if (e.DataView.Contains(StandardDataFormats.StorageItems))
				{
					var items = await e.DataView.GetStorageItemsAsync();
					if (items.Count > 0)
					{
						foreach (var item in items)
						{
							if (item is Windows.Storage.StorageFile file)
							{
								_fileMap[file.Name] = file.Path;
								string ext = Path.GetExtension(file.Name);

								if (ext.Equals(".srt", StringComparison.OrdinalIgnoreCase) || ext.Equals(".vtt", StringComparison.OrdinalIgnoreCase))
								{
									string srtContent = await File.ReadAllTextAsync(file.Path);
									droppedFiles.Add(new JsonObject
									{
										["name"] = file.Name,
										["type"] = "text/plain",
										["srtContent"] = srtContent
									});
								}
								else
								{
									string mimeType = GetMimeType(ext);
									string encodedFileName = Uri.EscapeDataString(file.Name);
									string cacheBuster = "?t=" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

									droppedFiles.Add(new JsonObject
									{
										["name"] = file.Name,
										["type"] = mimeType,
										["isVirtual"] = true,
										["videoUrl"] = $"https://video.rapt/{encodedFileName}{cacheBuster}",
										["audioUrl"] = $"https://audio.rapt/{encodedFileName}{cacheBuster}"
									});
								}
							}
						}
					}
				}
			}
			catch (Exception)
			{
			}
			finally
			{
				e.Handled = true;
				deferral.Complete();
				DragOverlay.Visibility = Visibility.Collapsed;
			}

			GC.Collect();
			GC.WaitForPendingFinalizers();
			await Task.Delay(100);

			if (PlayerWebView.CoreWebView2 != null)
			{
				if (droppedFiles.Count > 0)
				{
					var payload = new JsonObject
					{
						["type"] = "BATCH_PROCESS_FILES",
						["files"] = droppedFiles,
						["dropX"] = dropPos.X,
						["dropY"] = dropPos.Y
					};
					SendBridgeMessage(payload.ToJsonString());
				}
				SendBridgeMessage("{\"type\":\"DRAG_LEAVE\"}");
			}
		}

		public void LoadInitialFiles(IEnumerable<string> filePaths)
		{
			foreach (var path in filePaths)
			{
				string cleanPath = path.Trim('\"', '\'');
				if (!string.IsNullOrWhiteSpace(cleanPath))
				{
					_pendingFilePaths.Add(cleanPath);
				}
			}

			if (_isPageReady && _pendingFilePaths.Count > 0)
			{
				_ = ProcessBatchAsync([.. _pendingFilePaths]);
				_pendingFilePaths.Clear();
			}
		}

		private async Task ProcessBatchAsync(List<string> filePaths, bool isAdd = false)
		{
			var droppedFiles = new JsonArray();

			foreach (string filePath in filePaths)
			{
				if (!File.Exists(filePath)) continue;

				string fileName = Path.GetFileName(filePath);
				_fileMap[fileName] = filePath;
				string ext = Path.GetExtension(fileName);

				if (ext.Equals(".srt", StringComparison.OrdinalIgnoreCase) || ext.Equals(".vtt", StringComparison.OrdinalIgnoreCase))
				{
					string srtContent = await File.ReadAllTextAsync(filePath);
					droppedFiles.Add(new JsonObject
					{
						["name"] = fileName,
						["type"] = "text/plain",
						["srtContent"] = srtContent
					});
				}
				else
				{
					string mimeType = GetMimeType(ext);
					string encodedFileName = Uri.EscapeDataString(fileName);
					string cacheBuster = "?t=" + DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

					droppedFiles.Add(new JsonObject
					{
						["name"] = fileName,
						["type"] = mimeType,
						["isVirtual"] = true,
						["videoUrl"] = $"https://video.rapt/{encodedFileName}{cacheBuster}",
						["audioUrl"] = $"https://audio.rapt/{encodedFileName}{cacheBuster}"
					});
				}
			}

			if (droppedFiles.Count > 0)
			{
				var payload = new JsonObject
				{
					["type"] = "BATCH_PROCESS_FILES",
					["isAdd"] = isAdd,
					["files"] = droppedFiles
				};
				SendBridgeMessage(payload.ToJsonString());
			}
		}

		private async void InitializeWebViewAsync()
		{
			try
			{
				// Use Windows-native D3D11/MediaFoundation flags only (VaapiVideoDecoder is Linux-only and disrupts Windows D3D11 overlays).
				Environment.SetEnvironmentVariable(
					"WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
					"--autoplay-policy=no-user-gesture-required --enable-gpu-rasterization --enable-clear-hevc-for-testing --enable-features=MediaFoundationD3D11VideoCapture,PlatformHEVCDecoderSupport"
				);

				string userDataFolder = Path.Combine(_appDataRoot, "WebView2");
				Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", userDataFolder);

				await PlayerWebView.EnsureCoreWebView2Async();

				// REQUIRED FOR NVIDIA VSR: DWM rejects Hardware Overlays if the WebView2 surface has potential transparency.
				PlayerWebView.DefaultBackgroundColor = Colors.Black;

				// Let WebView2 handle file drops and pointer events natively
				var coreWv = PlayerWebView.CoreWebView2;
				coreWv.Settings.AreDefaultContextMenusEnabled = false;
				coreWv.Settings.IsStatusBarEnabled = false;
#if DEBUG
				coreWv.Settings.AreDevToolsEnabled = true;
#else
				coreWv.Settings.AreDevToolsEnabled = false;
#endif

				coreWv.NewWindowRequested += async (s, e) =>
				{
					e.Handled = true;
					if (Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? targetUri))
					{
						await Windows.System.Launcher.LaunchUriAsync(targetUri);
					}
				};

				// Sync WebView2 HTML Fullscreen API (btnFullscreen) with the native WinUI 3 Window
				coreWv.ContainsFullScreenElementChanged += (s, e) =>
				{
					bool isFullScreen = coreWv.ContainsFullScreenElement;
					if (isFullScreen && _isMiniPlayer)
					{
						_isMiniPlayer = false;
						_isMiniDragging = false;
						_miniResizeEdge = null;
						SendBridgeMessage("{\"type\":\"PIP_STATE\",\"active\":false}");
					}

					this.AppWindow.SetPresenter(
						isFullScreen
							? AppWindowPresenterKind.FullScreen
							: AppWindowPresenterKind.Default
					);
					AppTitleBar.Visibility = isFullScreen ? Visibility.Collapsed : Visibility.Visible;

					if (!isFullScreen && _hasSavedWindowBounds && this.AppWindow.Presenter is OverlappedPresenter presenter)
					{
						RestoreNormalWindowChrome(presenter);
						RestoreSavedWindowBounds(presenter);
					}
				};

				// Map the app's Assets folder to a virtual domain
				string assetsPath = Path.Combine(AppContext.BaseDirectory, "Assets");
				coreWv.SetVirtualHostNameToFolderMapping(
					"app.rapt",
					assetsPath,
					CoreWebView2HostResourceAccessKind.Allow
				);

				_ = Task.Run(() => PruneAudioCache(cleanPartFiles: true));

				// --- THE FIX: MANUAL MEDIA INTERCEPTION WITH FULL CORS & RANGE SUPPORT ---
				coreWv.AddWebResourceRequestedFilter("https://video.rapt/*", CoreWebView2WebResourceContext.All);
				coreWv.AddWebResourceRequestedFilter("https://audio.rapt/*", CoreWebView2WebResourceContext.All);

				coreWv.WebResourceRequested += async (s, e) =>
				{
					var deferral = e.GetDeferral();
					try
					{
						// 1. CORS Preflight for Cross-Origin Audio/Video pipelines
						if (e.Request.Method.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
						{
							e.Response = coreWv.Environment.CreateWebResourceResponse(
								null, 204, "No Content",
								"Access-Control-Allow-Origin: *\nAccess-Control-Allow-Methods: GET, OPTIONS\nAccess-Control-Allow-Headers: Range\nAccess-Control-Expose-Headers: Content-Range, Accept-Ranges, Content-Length"
							);
							return;
						}

						Uri uri = new(e.Request.Uri);
						string fileName = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'));

						if (_fileMap.TryGetValue(fileName, out string? fullPath) && File.Exists(fullPath))
						{
							if (uri.Host.Equals("audio.rapt", StringComparison.OrdinalIgnoreCase))
							{
								int trackIdx = 0;
								bool explicitTrack = false;
								if (uri.Query.Contains("track=", StringComparison.Ordinal))
								{
									string trackStr = TrackQueryRegex().Match(uri.Query).Groups[1].Value;
									if (int.TryParse(trackStr, out int parsedIdx))
									{
										trackIdx = parsedIdx;
										explicitTrack = true;
									}
								}

								var probe = await SubtitleExtractor.ProbeMediaAsync(fullPath, _shutdownCts.Token);
								string? trackCodec = probe.AudioTracks.Count > trackIdx ? probe.AudioTracks[trackIdx].Codec : null;
								bool isNativeCodec = SubtitleExtractor.IsChromiumNativeAudioCodec(trackCodec);
								bool needsTranscode = (explicitTrack && trackIdx > 0) || (probe.AudioTracks.Count > trackIdx && !isNativeCodec);

								if (needsTranscode)
								{
									string? cachedAudio = await GetOrTranscodeAudioTrackAsync(
										fullPath,
										trackIdx,
										trackCodec,
										probe.DurationSeconds,
										notifyToast: true,
										_shutdownCts.Token);
									if (cachedAudio != null && File.Exists(cachedAudio))
									{
										fullPath = cachedAudio;
									}
								}
								else
								{
									CancelActiveAudioTranscodeIfDifferent(fullPath);
								}
							}

							string mimeType = GetMimeType(Path.GetExtension(fullPath));

							// Use standard FileStream to allow concurrent FileAccess.Read bypassing WinRT locking overhead
							using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous);

							ulong totalSize = (ulong)fs.Length;
							ulong start = 0;
							ulong end = totalSize - 1;
							int statusCode = 200;
							string statusText = "OK";
							string rangeHeader = "";

							try
							{
								if (e.Request.Headers.Contains("Range"))
								{
									rangeHeader = e.Request.Headers.GetHeader("Range");
								}
							}
							catch { }

							const ulong maxChunkSize = 2 * 1024 * 1024; // 2 MB chunk cap to prevent full-file RAM buffering

							if (!string.IsNullOrEmpty(rangeHeader) && rangeHeader.StartsWith("bytes="))
							{
								var range = rangeHeader[6..].Split('-');
								if (ulong.TryParse(range[0], out ulong sVal)) start = sVal;
								if (range.Length > 1 && ulong.TryParse(range[1], out ulong eVal))
								{
									end = Math.Min(eVal, totalSize - 1);
								}
								else
								{
									end = Math.Min(start + maxChunkSize - 1, totalSize - 1);
								}

								statusCode = 206;
								statusText = "Partial Content";
							}

							ulong length = end - start + 1;

							// Create an IRandomAccessStream wrapper for the specific chunk Chromium requested
							var memoryStream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
							using (var dataWriter = new Windows.Storage.Streams.DataWriter(memoryStream))
							{
								byte[] buffer = new byte[length];
								fs.Seek((long)start, SeekOrigin.Begin);
								int totalRead = 0;
								while (totalRead < (int)length)
								{
									int bytesRead = await fs.ReadAsync(buffer.AsMemory(totalRead, (int)length - totalRead));
									if (bytesRead == 0) break;
									totalRead += bytesRead;
								}
								dataWriter.WriteBytes(buffer);
								await dataWriter.StoreAsync();
								await dataWriter.FlushAsync();
								dataWriter.DetachStream();
							}
							memoryStream.Seek(0);

							// Expose the precise byte ranges Chromium requested so it does not pause the stream engine
							string headers = $"Content-Type: {mimeType}\nAccept-Ranges: bytes\nContent-Length: {length}\nAccess-Control-Allow-Origin: *\nAccess-Control-Expose-Headers: Content-Range, Accept-Ranges, Content-Length";
							if (statusCode == 206)
							{
								headers += $"\nContent-Range: bytes {start}-{end}/{totalSize}";
							}

							e.Response = coreWv.Environment.CreateWebResourceResponse(
								memoryStream,
								statusCode,
								statusText,
								headers
							);
						}
						else
						{
							e.Response = coreWv.Environment.CreateWebResourceResponse(null, 404, "Not Found", "");
						}
					}
					catch (Exception)
					{
					}
					finally
					{
						deferral.Complete();
					}
				};

				// Handle messages from JS
				coreWv.WebMessageReceived += async (s, e) =>
				{
					try
					{
						string msg = e.TryGetWebMessageAsString();

						if (msg != null && msg.StartsWith("LOG:"))
						{
							System.Diagnostics.Debug.WriteLine($"[JS] {msg[4..]}");
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"BROWSE_MEDIA\""))
						{
							bool isAdd = (bool?)JsonNode.Parse(msg)?["isAdd"] ?? false;
							var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
							var picker = new Windows.Storage.Pickers.FileOpenPicker();
							WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
							picker.ViewMode = Windows.Storage.Pickers.PickerViewMode.List;
							picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.VideosLibrary;
							picker.FileTypeFilter.Add(".mp4");
							picker.FileTypeFilter.Add(".m4v");
							picker.FileTypeFilter.Add(".mov");
							picker.FileTypeFilter.Add(".mkv");
							picker.FileTypeFilter.Add(".webm");
							picker.FileTypeFilter.Add(".mp3");
							picker.FileTypeFilter.Add(".m4a");
							picker.FileTypeFilter.Add(".aac");
							picker.FileTypeFilter.Add(".wav");
							picker.FileTypeFilter.Add(".ogg");
							picker.FileTypeFilter.Add(".opus");
							picker.FileTypeFilter.Add(".flac");
							picker.FileTypeFilter.Add(".wma");
							picker.FileTypeFilter.Add(".ac3");
							picker.FileTypeFilter.Add(".dts");
							picker.FileTypeFilter.Add(".mka");
							picker.FileTypeFilter.Add(".aif");
							picker.FileTypeFilter.Add(".aiff");
							picker.FileTypeFilter.Add(".srt");
							picker.FileTypeFilter.Add(".vtt");

							var files = await picker.PickMultipleFilesAsync();
							if (files != null && files.Count > 0)
							{
								var paths = new List<string>();
								foreach (var f in files) paths.Add(f.Path);
								_ = ProcessBatchAsync(paths, isAdd);
							}
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"HIDE_CURSOR\""))
						{
							System.Diagnostics.Debug.WriteLine("[C#] HIDE_CURSOR message received from JS.");
							if (!_isNativeCursorHidden)
							{
								GetCursorPos(out _hidePosition);
								_cursorHideTime = DateTime.UtcNow;

								// WinUI 3 intercepts OS ShowCursor commands with its own input stack.
								// The native workaround to hide a cursor is assigning a Disposed InputSystemCursor to the ProtectedCursor property.
								var hiddenCursor = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Arrow);
								hiddenCursor.Dispose();
								typeof(Microsoft.UI.Xaml.UIElement).GetProperty("ProtectedCursor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(DragOverlay, hiddenCursor);

								DragOverlay.Visibility = Visibility.Visible;
								_isNativeCursorHidden = true;
								System.Diagnostics.Debug.WriteLine("[C#] DragOverlay shown with Disposed ProtectedCursor.");
							}
							else
							{
								System.Diagnostics.Debug.WriteLine("[C#] HIDE_CURSOR ignored: _isNativeCursorHidden is already true.");
							}
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"WAKE_LOCK\""))
						{
							bool active = (bool?)JsonNode.Parse(msg)?["active"] ?? false;
							SetWakeLock(active);
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"SET_ACCENT_COLOR\""))
						{
							var node = JsonNode.Parse(msg);
							string? accentHex = (string?)node?["accent"];
							string? borderHex = (string?)node?["border"];
							bool save = (bool?)node?["save"] ?? true;

							if (TryParseHexColor(accentHex, out var accentColor) && TryParseHexColor(borderHex, out var borderColor))
							{
								ApplyNativeAccentColor(accentColor, borderColor);
								if (save)
								{
									_ = SaveNativeAccentColorAsync(accentHex!, borderHex!);
								}
							}
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"SET_PIP\""))
						{
							var node = JsonNode.Parse(msg);
							bool active = (bool?)node?["active"] ?? false;
							double aspectRatio = (double?)node?["aspectRatio"] ?? (16.0 / 9.0);
							SetMiniPlayer(active, aspectRatio);
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"MINI_DRAG_START\""))
						{
							StartMiniDrag();
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"MINI_DRAG_MOVE\""))
						{
							UpdateMiniDrag();
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"MINI_DRAG_END\""))
						{
							_isMiniDragging = false;
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"MINI_RESIZE_START\""))
						{
							string? edge = (string?)JsonNode.Parse(msg)?["edge"];
							StartMiniResize(edge);
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"MINI_RESIZE_MOVE\""))
						{
							UpdateMiniResize();
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"MINI_RESIZE_END\""))
						{
							_miniResizeEdge = null;
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"SAVE_SCREENSHOT\""))
						{
							var node = JsonNode.Parse(msg);
							string? base64Data = (string?)node?["imageData"];
							string suggestedName = (string?)node?["fileName"] ?? "Rapt_Screenshot";

							if (!string.IsNullOrEmpty(base64Data))
							{
								byte[] imageBytes = Convert.FromBase64String(base64Data);

								foreach (char c in Path.GetInvalidFileNameChars())
								{
									suggestedName = suggestedName.Replace(c, '_');
								}

								var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
								var savePicker = new Windows.Storage.Pickers.FileSavePicker();
								WinRT.Interop.InitializeWithWindow.Initialize(savePicker, hwnd);
								savePicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.PicturesLibrary;
								savePicker.FileTypeChoices.Add("PNG Image", [".png"]);
								savePicker.SuggestedFileName = suggestedName;

								var file = await savePicker.PickSaveFileAsync();
								if (file != null)
								{
									await Windows.Storage.FileIO.WriteBytesAsync(file, imageBytes);
									SendBridgeMessage("{\"type\":\"SCREENSHOT_SAVED\"}");
								}
							}
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"BRIDGE_READY\""))
						{
							SetWakeLock(false);
							if (_isMiniPlayer) SetMiniPlayer(false);
							_isPageReady = true;

							if (File.Exists(_playlistFile))
							{
								try
								{
									if (JsonNode.Parse(File.ReadAllText(_playlistFile)) is JsonArray json)
									{
										var restoreNames = new JsonArray();
										foreach (var item in json)
										{
											string? name = (string?)item?["name"];
											string? path = (string?)item?["path"];

											if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path) && File.Exists(path))
											{
												_fileMap[name] = path;
												restoreNames.Add(name);
											}
										}
										if (restoreNames.Count > 0)
										{
											SendBridgeMessage(new JsonObject
											{
												["type"] = "RESTORE_PLAYLIST",
												["items"] = restoreNames,
												["isAutoRestore"] = true
											}.ToJsonString());
										}
									}
								}
								catch (Exception ex)
								{
									Debug.WriteLine($"[C#] Failed to restore playlist: {ex}");
								}
							}

							if (_pendingFilePaths.Count > 0)
							{
								_ = ProcessBatchAsync([.. _pendingFilePaths]);
								_pendingFilePaths.Clear();
							}
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"SAVE_PLAYLIST\""))
						{
							if (JsonNode.Parse(msg)?["items"] is JsonArray items)
							{
								var saveArray = new JsonArray();
								foreach (var item in items)
								{
									string? name = (string?)item;
									if (name != null && _fileMap.TryGetValue(name, out string? fullPath) && fullPath != null)
									{
										saveArray.Add(new JsonObject { ["name"] = name, ["path"] = fullPath });
									}
								}
								await _playlistSaveLock.WaitAsync();
								try
								{
									Directory.CreateDirectory(Path.GetDirectoryName(_playlistFile)!);
									await File.WriteAllTextAsync(_playlistFile, saveArray.ToJsonString());
								}
								finally
								{
									_playlistSaveLock.Release();
								}
							}
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"EXPORT_PLAYLIST\""))
						{
							if (JsonNode.Parse(msg)?["items"] is JsonArray items)
							{
								var saveArray = new JsonArray();
								foreach (var item in items)
								{
									string? name = (string?)item;
									if (name != null && _fileMap.TryGetValue(name, out string? fullPath) && fullPath != null)
									{
										saveArray.Add(new JsonObject { ["name"] = name, ["path"] = fullPath });
									}
								}

								var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
								var savePicker = new Windows.Storage.Pickers.FileSavePicker();
								WinRT.Interop.InitializeWithWindow.Initialize(savePicker, hwnd);
								savePicker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
								savePicker.FileTypeChoices.Add("JSON Playlist", [".json"]);
								savePicker.SuggestedFileName = "Rapt_Playlist";

								var file = await savePicker.PickSaveFileAsync();
								if (file != null)
								{
									await Windows.Storage.FileIO.WriteTextAsync(file, saveArray.ToJsonString());
								}
							}
						}

						if (msg != null && msg.Contains("IMPORT_PLAYLIST"))
						{
							if (e.AdditionalObjects != null)
							{
								foreach (var obj in e.AdditionalObjects)
								{
									if (obj is CoreWebView2File webFile && !string.IsNullOrEmpty(webFile.Path))
									{
										try
										{
											if (JsonNode.Parse(File.ReadAllText(webFile.Path)) is JsonArray json)
											{
												var restoreNames = new JsonArray();
												foreach (var item in json)
												{
													string? name = (string?)item?["name"];
													string? path = (string?)item?["path"];

													if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(path) && File.Exists(path))
													{
														_fileMap[name] = path;
														restoreNames.Add(name);
													}
												}
												if (restoreNames.Count > 0)
												{
													SendBridgeMessage(new JsonObject { ["type"] = "RESTORE_PLAYLIST", ["items"] = restoreNames }.ToJsonString());
												}
											}
										}
										catch { }
									}
								}
							}
						}

						if (msg != null && msg.Contains("\"type\":\"DROP_FILES\""))
						{
							bool isAdd = (bool?)JsonNode.Parse(msg)?["isAdd"] ?? false;
							if (e.AdditionalObjects != null)
							{
								var paths = new List<string>();
								foreach (var obj in e.AdditionalObjects)
								{
									if (obj is CoreWebView2File webFile && !string.IsNullOrEmpty(webFile.Path))
									{
										paths.Add(webFile.Path);
									}
								}
								if (paths.Count > 0)
								{
									_ = ProcessBatchAsync(paths, isAdd);
								}
							}
							return;
						}

						if (msg != null && msg.Contains("\"type\":\"EXTRACT_EMBEDDED\""))
						{
							System.Diagnostics.Debug.WriteLine($"[C#] Received EXTRACT_EMBEDDED message.");
							string? fileName = ((string?)JsonNode.Parse(msg)?["fileName"])?.Trim();

							if (fileName != null && !_fileMap.ContainsKey(fileName) && e.AdditionalObjects != null)
							{
								foreach (var obj in e.AdditionalObjects)
								{
									if (obj is CoreWebView2File webFile && !string.IsNullOrEmpty(webFile.Path))
									{
										_fileMap[fileName] = webFile.Path;
										break;
									}
								}
							}

							if (fileName != null && _fileMap.TryGetValue(fileName, out string? videoPath) && videoPath != null)
							{
								System.Diagnostics.Debug.WriteLine($"[C#] Found file in _fileMap. Path: {videoPath}");
								_subtitleCts?.Cancel();
								_subtitleCts?.Dispose();
								_subtitleCts = new CancellationTokenSource();
								var token = _subtitleCts.Token;

								_ = Task.Run(async () =>
								{
									System.Diagnostics.Debug.WriteLine($"[C#] Starting probe and extraction task for: {videoPath}");
									var probe = await SubtitleExtractor.ProbeMediaAsync(videoPath, token);

									DispatcherQueue.TryEnqueue(() =>
									{
										if (token.IsCancellationRequested) return;

										SendBridgeMessage(new JsonObject
										{
											["type"] = "MEDIA_INFO",
											["videoName"] = fileName,
											["container"] = probe.ContainerFormat,
											["videoCodec"] = probe.Video?.Codec ?? "",
											["pixelFormat"] = probe.Video?.PixelFormat ?? "",
											["videoProfile"] = probe.Video?.Profile ?? "",
											["audioCount"] = probe.AudioTracks.Count,
											["audioCodec"] = probe.AudioTracks.Count > 0 ? probe.AudioTracks[0].Codec : ""
										}.ToJsonString());

										if (probe.AudioTracks.Count > 0)
										{
											var audioArray = new JsonArray();
											foreach (var at in probe.AudioTracks)
											{
												audioArray.Add(new JsonObject { ["trackIndex"] = at.TrackIndex, ["name"] = at.DisplayName });
											}
											SendBridgeMessage(new JsonObject { ["type"] = "LOAD_AUDIO_TRACKS", ["videoName"] = fileName, ["tracks"] = audioArray }.ToJsonString());
										}
									});

									var extractedSubs = await SubtitleExtractor.ExtractAllSrtAsync(videoPath, token);

									DispatcherQueue.TryEnqueue(() =>
									{
										if (!token.IsCancellationRequested && extractedSubs.Count > 0)
										{
											System.Diagnostics.Debug.WriteLine($"[C#] Extraction successful. Sending LOAD_EMBEDDED_SUBS payload to HTML.");
											var tracksArray = new JsonArray();
											foreach (var sub in extractedSubs)
											{
												tracksArray.Add(new JsonObject { ["trackIndex"] = sub.Key, ["content"] = sub.Value });
											}
											SendBridgeMessage(new JsonObject { ["type"] = "LOAD_EMBEDDED_SUBS", ["videoName"] = fileName, ["tracks"] = tracksArray }.ToJsonString());
										}
										else if (!token.IsCancellationRequested)
										{
											System.Diagnostics.Debug.WriteLine($"[C#] Extraction yielded no data or failed. Sending NO_SUBS_FOUND payload.");
											SendBridgeMessage(new JsonObject { ["type"] = "NO_SUBS_FOUND" }.ToJsonString());
										}
									});
								});
							}
							else
							{
								System.Diagnostics.Debug.WriteLine($"[C#] ERROR: FileName '{fileName}' was null or NOT found in _fileMap. Sending NO_SUBS_FOUND payload fallback.");
								var nonePayload = new JsonObject
								{
									["type"] = "NO_SUBS_FOUND"
								};
								SendBridgeMessage(nonePayload.ToJsonString());
							}
						}
					}
					catch (Exception ex)
					{
						Debug.WriteLine($"[C#] WebMessageReceived error: {ex}");
					}
				};

				// Intercept files dragged & dropped directly from Windows Explorer if you also want auto-demuxing on drop
				bool isPackaged = false;
				try
				{
					isPackaged = Windows.ApplicationModel.Package.Current != null;
				}
				catch
				{
					isPackaged = false;
				}

				PlayerWebView.Source = new Uri($"https://app.rapt/index.html?isNative=1&isPackaged={(isPackaged ? "1" : "0")}&t={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}");

				// _isPageReady is deferred until BRIDGE_READY is received from JS
			}
			catch (Exception)
			{
			}
		}

		private void SendBridgeMessage(string json)
		{
			PlayerWebView.CoreWebView2.PostWebMessageAsString(json);
		}

		private static bool TryParseHexColor(string? hex, out Color color)
		{
			color = default;
			if (string.IsNullOrWhiteSpace(hex)) return false;
			ReadOnlySpan<char> span = hex.AsSpan().Trim();
			if (span.StartsWith("#")) span = span[1..];
			if (span.Length != 6) return false;
			if (byte.TryParse(span[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r)
				&& byte.TryParse(span[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g)
				&& byte.TryParse(span[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
			{
				color = Color.FromArgb(255, r, g, b);
				return true;
			}
			return false;
		}

		private void ConfigureCustomTitleBar()
		{
			var titleBar = this.AppWindow.TitleBar;
			titleBar.ExtendsContentIntoTitleBar = true;
			titleBar.ButtonBackgroundColor = Colors.Transparent;
			titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 50, 50, 50);
			titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
			ApplyNativeAccentColor(_currentAccentColor, _currentBorderColor);
		}

		private void ApplyNativeAccentColor(Color accentColor, Color borderColor)
		{
			_currentAccentColor = accentColor;
			_currentBorderColor = borderColor;

			AppTitleText.Foreground = new SolidColorBrush(accentColor);

			var titleBar = this.AppWindow.TitleBar;
			titleBar.ButtonForegroundColor = accentColor;
			titleBar.ButtonHoverForegroundColor = accentColor;
			titleBar.ButtonPressedForegroundColor = accentColor;
			titleBar.ButtonInactiveForegroundColor = Color.FromArgb(128, accentColor.R, accentColor.G, accentColor.B);

			if (!_isMiniPlayer)
			{
				int colorRef = (borderColor.B << 16) | (borderColor.G << 8) | borderColor.R;
				DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, ref colorRef, 4);
			}
		}

		private void LoadSavedAccentColor()
		{
			Color accentColor = Color.FromArgb(255, 85, 255, 0);
			Color borderColor = Color.FromArgb(255, 17, 34, 17);

			try
			{
				if (File.Exists(_accentFile) && JsonNode.Parse(File.ReadAllText(_accentFile)) is JsonObject obj)
				{
					if (TryParseHexColor((string?)obj["accent"], out var savedAccent))
						accentColor = savedAccent;
					if (TryParseHexColor((string?)obj["border"], out var savedBorder))
						borderColor = savedBorder;
				}
			}
			catch { }

			ApplyNativeAccentColor(accentColor, borderColor);
		}

		private async Task SaveNativeAccentColorAsync(string accentHex, string borderHex)
		{
			await _accentSaveLock.WaitAsync();
			try
			{
				Directory.CreateDirectory(Path.GetDirectoryName(_accentFile)!);
				var json = new JsonObject
				{
					["accent"] = accentHex,
					["border"] = borderHex
				}.ToJsonString();
				await File.WriteAllTextAsync(_accentFile, json);
			}
			catch { }
			finally
			{
				_accentSaveLock.Release();
			}
		}

		private void SetWakeLock(bool active)
		{
			if (_isWakeLockActive == active) return;
			uint flags = active ? (ES_CONTINUOUS | ES_DISPLAY_REQUIRED | ES_SYSTEM_REQUIRED) : ES_CONTINUOUS;
			if (SetThreadExecutionState(flags) != 0)
			{
				_isWakeLockActive = active;
			}
		}

		private void RestoreNormalWindowChrome(OverlappedPresenter presenter)
		{
			presenter.IsAlwaysOnTop = false;

			if (_hasSavedWinStyles)
			{
				SetWindowLongPtr(_hwnd, GWL_STYLE, _savedWinStyle);
				SetWindowLongPtr(_hwnd, GWL_EXSTYLE, _savedWinExStyle);
				_hasSavedWinStyles = false;
				SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0,
					SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
			}

			presenter.SetBorderAndTitleBar(true, true);
			presenter.IsResizable = true;
			presenter.IsMinimizable = true;
			presenter.IsMaximizable = true;

			int defaultCorner = DWMWCP_DEFAULT;
			DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref defaultCorner, 4);

			this.SystemBackdrop = new MicaBackdrop();
			int isDarkMode = 1;
			DwmSetWindowAttribute(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref isDarkMode, 4);

			ConfigureCustomTitleBar();
			AppTitleBar.Visibility = Visibility.Visible;
		}

		private void RestoreSavedWindowBounds(OverlappedPresenter presenter)
		{
			if (!_hasSavedWindowBounds) return;
			this.AppWindow.MoveAndResize(new RectInt32(_savedWindowPos.X, _savedWindowPos.Y, _savedWindowSize.Width, _savedWindowSize.Height));
			if (_savedPresenterState == OverlappedPresenterState.Maximized)
			{
				presenter.Maximize();
			}
			_hasSavedWindowBounds = false;
		}

		private void SetMiniPlayer(bool active, double aspectRatio = 16.0 / 9.0)
		{
			if (_isMiniPlayer == active) return;

			if (this.AppWindow.Presenter is not OverlappedPresenter presenter)
			{
				this.AppWindow.SetPresenter(AppWindowPresenterKind.Default);
				AppTitleBar.Visibility = Visibility.Visible;
				if (this.AppWindow.Presenter is not OverlappedPresenter fallbackPresenter) return;
				presenter = fallbackPresenter;
			}

			if (active)
			{
				_savedPresenterState = presenter.State;
				if (presenter.State != OverlappedPresenterState.Restored)
				{
					presenter.Restore();
				}
				_savedWindowPos = this.AppWindow.Position;
				_savedWindowSize = this.AppWindow.Size;
				_hasSavedWindowBounds = true;

				double scale = PlayerWebView.XamlRoot?.RasterizationScale ?? 1.0;
				double clampedAspect = Math.Clamp(double.IsFinite(aspectRatio) && aspectRatio > 0 ? aspectRatio : (16.0 / 9.0), 0.5, 3.0);
				_miniAspectRatio = clampedAspect;

				int miniW = (int)Math.Round(480 * scale);
				int miniH = (int)Math.Round(miniW / clampedAspect);
				int maxH = (int)Math.Round(520 * scale);
				if (miniH > maxH)
				{
					miniH = maxH;
					miniW = Math.Max((int)Math.Round(260 * scale), (int)Math.Round(miniH * clampedAspect));
				}

				var workArea = DisplayArea.GetFromWindowId(this.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
				int margin = (int)Math.Round(20 * scale);
				int targetX = workArea.X + workArea.Width - miniW - margin;
				int targetY = workArea.Y + workArea.Height - miniH - margin;

				if (!_hasSavedWinStyles)
				{
					_savedWinStyle = GetWindowLongPtr(_hwnd, GWL_STYLE);
					_savedWinExStyle = GetWindowLongPtr(_hwnd, GWL_EXSTYLE);
					_hasSavedWinStyles = true;
				}

				_isMiniPlayer = true;
				AppTitleBar.Visibility = Visibility.Collapsed;
				this.AppWindow.TitleBar.ExtendsContentIntoTitleBar = false;
				this.SystemBackdrop = null;

				presenter.IsMinimizable = false;
				presenter.IsMaximizable = false;
				presenter.IsResizable = false;
				presenter.SetBorderAndTitleBar(false, false);
				presenter.IsAlwaysOnTop = true;

				nint borderlessStyle = GetWindowLongPtr(_hwnd, GWL_STYLE) & ~(nint)(WS_CAPTION | WS_THICKFRAME | WS_BORDER | WS_DLGFRAME);
				nint borderlessExStyle = GetWindowLongPtr(_hwnd, GWL_EXSTYLE) & ~(nint)(WS_EX_DLGMODALFRAME | WS_EX_WINDOWEDGE | WS_EX_CLIENTEDGE);
				SetWindowLongPtr(_hwnd, GWL_STYLE, borderlessStyle);
				SetWindowLongPtr(_hwnd, GWL_EXSTYLE, borderlessExStyle);

				SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0,
					SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);

				this.AppWindow.MoveAndResize(new RectInt32(targetX, targetY, miniW, miniH));

				int backdropNone = DWMSBT_NONE;
				DwmSetWindowAttribute(_hwnd, DWMWA_SYSTEMBACKDROP_TYPE, ref backdropNone, 4);
				var zeroMargins = new MARGINS();
				DwmExtendFrameIntoClientArea(_hwnd, ref zeroMargins);
				int doNotRound = DWMWCP_DONOTROUND;
				DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref doNotRound, 4);
				int noBorder = DWMWA_COLOR_NONE;
				DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, ref noBorder, 4);
			}
			else
			{
				_isMiniPlayer = false;
				_isMiniDragging = false;
				_miniResizeEdge = null;

				RestoreNormalWindowChrome(presenter);
				RestoreSavedWindowBounds(presenter);
			}

			if (PlayerWebView.CoreWebView2 != null)
			{
				SendBridgeMessage($"{{\"type\":\"PIP_STATE\",\"active\":{(_isMiniPlayer ? "true" : "false")}}}");
			}
		}

		private void StartMiniDrag()
		{
			if (!_isMiniPlayer) return;
			if (GetCursorPos(out _miniDragStartCursor))
			{
				_miniDragStartWindowPos = this.AppWindow.Position;
				_isMiniDragging = true;
			}
		}

		private void UpdateMiniDrag()
		{
			if (!_isMiniPlayer || !_isMiniDragging) return;
			if (!GetCursorPos(out POINT cur)) return;
			int newX = _miniDragStartWindowPos.X + (cur.X - _miniDragStartCursor.X);
			int newY = _miniDragStartWindowPos.Y + (cur.Y - _miniDragStartCursor.Y);
			this.AppWindow.Move(new PointInt32(newX, newY));
		}

		private void StartMiniResize(string? edge)
		{
			if (!_isMiniPlayer || string.IsNullOrEmpty(edge)) return;
			if (GetCursorPos(out _miniResizeStartCursor))
			{
				_miniResizeEdge = edge;
				_miniResizeStartPos = this.AppWindow.Position;
				_miniResizeStartSize = this.AppWindow.Size;
			}
		}

		private void UpdateMiniResize()
		{
			if (!_isMiniPlayer || string.IsNullOrEmpty(_miniResizeEdge)) return;
			if (!GetCursorPos(out POINT cur)) return;

			double scale = PlayerWebView.XamlRoot?.RasterizationScale ?? 1.0;
			var workArea = DisplayArea.GetFromWindowId(this.AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;

			double aspect = _miniAspectRatio;
			int minW = (int)Math.Round(260 * scale);
			int minH = (int)Math.Round(150 * scale);
			int maxW = Math.Max(1, (int)Math.Round(Math.Min(workArea.Width * 0.75, 960 * scale)));
			int maxH = Math.Max(1, (int)Math.Round(Math.Min(workArea.Height * 0.75, 720 * scale)));

			minW = Math.Max(minW, (int)Math.Round(minH * aspect));
			maxW = Math.Min(maxW, (int)Math.Round(maxH * aspect));
			if (minW > maxW) minW = maxW;

			int dx = cur.X - _miniResizeStartCursor.X;
			int dy = cur.Y - _miniResizeStartCursor.Y;

			int newW;
			if (_miniResizeEdge == "n" || _miniResizeEdge == "s")
			{
				int rawH = _miniResizeEdge == "s"
					? _miniResizeStartSize.Height + dy
					: _miniResizeStartSize.Height - dy;
				newW = (int)Math.Round(rawH * aspect);
			}
			else
			{
				newW = _miniResizeEdge.Contains('w')
					? _miniResizeStartSize.Width - dx
					: _miniResizeStartSize.Width + dx;
			}

			newW = Math.Clamp(newW, minW, maxW);
			int newH = Math.Max(1, (int)Math.Round(newW / aspect));

			int newX = _miniResizeEdge.Contains('w')
				? _miniResizeStartPos.X + (_miniResizeStartSize.Width - newW)
				: _miniResizeStartPos.X;
			int newY = _miniResizeEdge.Contains('n')
				? _miniResizeStartPos.Y + (_miniResizeStartSize.Height - newH)
				: _miniResizeStartPos.Y;

			this.AppWindow.MoveAndResize(new RectInt32(newX, newY, newW, newH));
		}

		private void WakeCursor(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
		{
			if (_isNativeCursorHidden)
			{
				double elapsedMs = (DateTime.UtcNow - _cursorHideTime).TotalMilliseconds;
				if (elapsedMs > 150)
				{
					bool isSenderDragOverlay = object.ReferenceEquals(sender, DragOverlay) || (sender is FrameworkElement fe && fe.Name == "DragOverlay");
					System.Diagnostics.Debug.WriteLine($"[C#] WakeCursor evaluating > 150ms. Sender: {sender?.GetType().Name}. isSenderDragOverlay: {isSenderDragOverlay}");

					if (isSenderDragOverlay && e != null)
					{
						bool gotPos = GetCursorPos(out POINT currentPos);
						if (gotPos)
						{
							int diffX = Math.Abs(currentPos.X - _hidePosition.X);
							int diffY = Math.Abs(currentPos.Y - _hidePosition.Y);
							System.Diagnostics.Debug.WriteLine($"[C#] WakeCursor position check. Current: {currentPos.X},{currentPos.Y}. Hidden at: {_hidePosition.X},{_hidePosition.Y}. Diff: {diffX},{diffY}");

							if (diffX < 5 && diffY < 5)
							{
								System.Diagnostics.Debug.WriteLine("[C#] WakeCursor BLOCKED: Mouse is physically stationary (<5px). Returning.");
								return; // Block synthetic layout events when mouse is physically stationary
							}
						}
						else
						{
							System.Diagnostics.Debug.WriteLine("[C#] WakeCursor GetCursorPos failed.");
						}
					}

					System.Diagnostics.Debug.WriteLine($"[C#] WakeCursor executing unhide. Elapsed: {elapsedMs:F1}ms");

					var arrowCursor = Microsoft.UI.Input.InputSystemCursor.Create(Microsoft.UI.Input.InputSystemCursorShape.Arrow);
					typeof(Microsoft.UI.Xaml.UIElement).GetProperty("ProtectedCursor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(DragOverlay, arrowCursor);

					_isNativeCursorHidden = false;
					DragOverlay.Visibility = Visibility.Collapsed;
					System.Diagnostics.Debug.WriteLine("[C#] DragOverlay.Visibility set to Collapsed.");
				}
				else
				{
					System.Diagnostics.Debug.WriteLine($"[C#] WakeCursor ignored: Triggered too soon ({elapsedMs:F1}ms < 150ms) after hide event.");
				}
			}
		}

		private static string GetMimeType(string ext)
		{
			if (ext.Equals(".mp4", StringComparison.OrdinalIgnoreCase)) return "video/mp4";
			if (ext.Equals(".m4v", StringComparison.OrdinalIgnoreCase)) return "video/mp4";
			if (ext.Equals(".mov", StringComparison.OrdinalIgnoreCase)) return "video/quicktime";
			if (ext.Equals(".webm", StringComparison.OrdinalIgnoreCase)) return "video/webm";
			if (ext.Equals(".mkv", StringComparison.OrdinalIgnoreCase)) return "video/x-matroska";
			if (ext.Equals(".mp3", StringComparison.OrdinalIgnoreCase)) return "audio/mpeg";
			if (ext.Equals(".m4a", StringComparison.OrdinalIgnoreCase)) return "audio/mp4";
			if (ext.Equals(".aac", StringComparison.OrdinalIgnoreCase)) return "audio/aac";
			if (ext.Equals(".wav", StringComparison.OrdinalIgnoreCase)) return "audio/wav";
			if (ext.Equals(".ogg", StringComparison.OrdinalIgnoreCase)) return "audio/ogg";
			if (ext.Equals(".opus", StringComparison.OrdinalIgnoreCase)) return "audio/opus";
			if (ext.Equals(".flac", StringComparison.OrdinalIgnoreCase)) return "audio/flac";
			if (ext.Equals(".wma", StringComparison.OrdinalIgnoreCase)) return "audio/x-ms-wma";
			if (ext.Equals(".ac3", StringComparison.OrdinalIgnoreCase)) return "audio/ac3";
			if (ext.Equals(".dts", StringComparison.OrdinalIgnoreCase)) return "audio/vnd.dts";
			if (ext.Equals(".mka", StringComparison.OrdinalIgnoreCase)) return "audio/x-matroska";
			if (ext.Equals(".aif", StringComparison.OrdinalIgnoreCase) || ext.Equals(".aiff", StringComparison.OrdinalIgnoreCase)) return "audio/aiff";
			return "application/octet-stream";
		}

		private static bool TryGetStreamCopyFormat(string? codec, out string extension, out string ffmpegFormat)
		{
			if (!string.IsNullOrWhiteSpace(codec))
			{
				if (codec.Equals("aac", StringComparison.OrdinalIgnoreCase))
				{
					extension = ".m4a";
					ffmpegFormat = "mp4";
					return true;
				}
				if (codec.Equals("mp3", StringComparison.OrdinalIgnoreCase) || codec.Equals("mp3float", StringComparison.OrdinalIgnoreCase))
				{
					extension = ".mp3";
					ffmpegFormat = "mp3";
					return true;
				}
				if (codec.Equals("opus", StringComparison.OrdinalIgnoreCase) || codec.Equals("vorbis", StringComparison.OrdinalIgnoreCase))
				{
					extension = ".ogg";
					ffmpegFormat = "ogg";
					return true;
				}
			}

			extension = ".mp3";
			ffmpegFormat = "mp3";
			return false;
		}

		private void SendAudioTranscodeStatus(bool active, bool completed, int progress, string? label = null)
		{
			var payload = new JsonObject
			{
				["type"] = "AUDIO_TRANSCODING",
				["active"] = active,
				["completed"] = completed,
				["progress"] = progress
			};
			if (!string.IsNullOrEmpty(label))
			{
				payload["label"] = label;
			}
			string json = payload.ToJsonString();

			DispatcherQueue.TryEnqueue(() =>
			{
				if (PlayerWebView.CoreWebView2 != null)
					SendBridgeMessage(json);
			});
		}

		private void CancelActiveAudioTranscodeIfDifferent(string sourcePath)
		{
			bool cancelled = false;
			lock (_activeTranscodeLock)
			{
				if (_activeTranscodeSourcePath != null && !_activeTranscodeSourcePath.Equals(sourcePath, StringComparison.OrdinalIgnoreCase))
				{
					try { _activeTranscodeCts?.Cancel(); } catch { }
					_activeTranscodeCts?.Dispose();
					_activeTranscodeCts = null;
					_activeTranscodeKey = null;
					_activeTranscodeSourcePath = null;
					cancelled = true;
				}
			}

			if (cancelled)
			{
				SendAudioTranscodeStatus(active: false, completed: false, progress: 0);
			}
		}

		private async Task<bool> RunFfmpegAudioAsync(
			string ffmpeg,
			IReadOnlyList<string> args,
			string partFile,
			double durationSeconds,
			bool notifyToast,
			string? label,
			CancellationToken cancellationToken)
		{
			var psi = new ProcessStartInfo
			{
				FileName = ffmpeg,
				CreateNoWindow = true,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				StandardOutputEncoding = Encoding.UTF8
			};
			foreach (var arg in args) psi.ArgumentList.Add(arg);
			psi.ArgumentList.Add(partFile);

			using var proc = Process.Start(psi);
			if (proc == null) return false;

			long lastReportMs = 0;
			int lastReportedPct = -1;
			var sw = Stopwatch.StartNew();

			var readTask = Task.Run(async () =>
			{
				try
				{
					string? line;
					while ((line = await proc.StandardOutput.ReadLineAsync(cancellationToken)) != null)
					{
						if (!notifyToast || durationSeconds <= 0) continue;

						double currentSec = -1;
						if (line.StartsWith("out_time_us=", StringComparison.Ordinal))
						{
							if (long.TryParse(line.AsSpan(12), out long us) && us >= 0)
							{
								currentSec = us / 1_000_000.0;
							}
						}
						else if (line.StartsWith("out_time=", StringComparison.Ordinal))
						{
							var m = FfmpegOutTimeRegex().Match(line[9..].Trim());
							if (m.Success
								&& int.TryParse(m.Groups["h"].Value, out int h)
								&& int.TryParse(m.Groups["m"].Value, out int min)
								&& double.TryParse(m.Groups["s"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double sec))
							{
								currentSec = (h * 3600.0) + (min * 60.0) + sec;
							}
						}

						if (currentSec >= 0)
						{
							int pct = Math.Clamp((int)Math.Round((currentSec / durationSeconds) * 100.0), 0, 99);
							long nowMs = sw.ElapsedMilliseconds;
							if (pct != lastReportedPct && (nowMs - lastReportMs >= 150 || pct == 99))
							{
								lastReportedPct = pct;
								lastReportMs = nowMs;
								SendAudioTranscodeStatus(active: true, completed: false, progress: pct, label: label);
							}
						}
					}
				}
				catch (OperationCanceledException) { }
				catch { }
			}, CancellationToken.None);

			try
			{
				await proc.WaitForExitAsync(cancellationToken);
				await readTask;
			}
			catch (OperationCanceledException)
			{
				try { proc.Kill(entireProcessTree: true); } catch { }
				await readTask;
				throw;
			}

			return proc.ExitCode == 0 && File.Exists(partFile) && new FileInfo(partFile).Length > 0;
		}

		private async Task<string?> GetOrTranscodeAudioTrackAsync(
			string sourcePath,
			int trackIdx,
			string? trackCodec,
			double durationSeconds,
			bool notifyToast,
			CancellationToken cancellationToken)
		{
			string? ffmpeg = SubtitleExtractor.ResolveFfmpegPath();
			if (ffmpeg == null) return null;

			var fi = new FileInfo(sourcePath);
			if (!fi.Exists) return null;

			string keyInput = $"{fi.FullName}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}|{trackIdx}";
			string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keyInput)))[..16];
			string basePath = Path.Combine(_audioCacheDir, $"{hash}_t{trackIdx}");

			string copyExt = ".mp3";
			string copyFormat = "mp3";
			bool canStreamCopy = trackIdx > 0
				&& SubtitleExtractor.IsChromiumNativeAudioCodec(trackCodec)
				&& TryGetStreamCopyFormat(trackCodec, out copyExt, out copyFormat);

			string copyTarget = basePath + copyExt;
			string mp3Target = basePath + ".mp3";

			Directory.CreateDirectory(_audioCacheDir);

			if (canStreamCopy && File.Exists(copyTarget))
			{
				try { File.SetLastWriteTimeUtc(copyTarget, DateTime.UtcNow); } catch { }
				return copyTarget;
			}
			if (File.Exists(mp3Target))
			{
				try { File.SetLastWriteTimeUtc(mp3Target, DateTime.UtcNow); } catch { }
				return mp3Target;
			}

			CancellationToken transcodeToken;
			lock (_activeTranscodeLock)
			{
				if (_activeTranscodeKey != null && !_activeTranscodeKey.Equals(basePath, StringComparison.OrdinalIgnoreCase))
				{
					try { _activeTranscodeCts?.Cancel(); } catch { }
					_activeTranscodeCts?.Dispose();
					_activeTranscodeCts = null;
				}
				if (_activeTranscodeCts == null || _activeTranscodeCts.IsCancellationRequested)
				{
					_activeTranscodeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
					_activeTranscodeKey = basePath;
					_activeTranscodeSourcePath = sourcePath;
				}
				transcodeToken = _activeTranscodeCts.Token;
			}

			var fileLock = _audioTranscodeLocks.GetOrAdd(basePath, _ => new SemaphoreSlim(1, 1));
			await fileLock.WaitAsync(transcodeToken);
			try
			{
				if (canStreamCopy && File.Exists(copyTarget))
				{
					try { File.SetLastWriteTimeUtc(copyTarget, DateTime.UtcNow); } catch { }
					return copyTarget;
				}
				if (File.Exists(mp3Target))
				{
					try { File.SetLastWriteTimeUtc(mp3Target, DateTime.UtcNow); } catch { }
					return mp3Target;
				}

				string toastLabel = canStreamCopy
					? "Extracting audio track..."
					: "Converting unsupported audio track...";

				if (notifyToast)
				{
					SendAudioTranscodeStatus(active: true, completed: false, progress: durationSeconds > 0 ? 0 : -1, label: toastLabel);
				}

				string? producedTarget = null;
				string copyPart = copyTarget + ".part";
				string mp3Part = mp3Target + ".part";

				try
				{
					if (canStreamCopy)
					{
						var copyArgs = new List<string>
						{
							"-y", "-v", "error", "-nostdin", "-nostats", "-progress", "pipe:1",
							"-i", sourcePath,
							"-vn", "-sn", "-dn",
							"-map", $"0:a:{trackIdx}",
							"-c:a", "copy"
						};
						if (copyFormat == "mp4")
						{
							copyArgs.Add("-movflags");
							copyArgs.Add("+faststart");
						}
						copyArgs.Add("-f");
						copyArgs.Add(copyFormat);

						if (await RunFfmpegAudioAsync(ffmpeg, copyArgs, copyPart, durationSeconds, notifyToast, toastLabel, transcodeToken))
						{
							File.Move(copyPart, copyTarget, overwrite: true);
							producedTarget = copyTarget;
						}
					}

					if (producedTarget == null)
					{
						toastLabel = "Converting unsupported audio track...";
						if (canStreamCopy && notifyToast)
						{
							SendAudioTranscodeStatus(active: true, completed: false, progress: durationSeconds > 0 ? 0 : -1, label: toastLabel);
						}

						var transcodeArgs = new List<string>
						{
							"-y", "-v", "error", "-nostdin", "-nostats", "-progress", "pipe:1",
							"-i", sourcePath,
							"-vn", "-sn", "-dn",
							"-map", $"0:a:{trackIdx}",
							"-ac", "2",
							"-ar", "48000",
							"-c:a", "libmp3lame",
							"-b:a", "192k",
							"-compression_level", "7",
							"-f", "mp3"
						};

						if (await RunFfmpegAudioAsync(ffmpeg, transcodeArgs, mp3Part, durationSeconds, notifyToast, toastLabel, transcodeToken))
						{
							File.Move(mp3Part, mp3Target, overwrite: true);
							producedTarget = mp3Target;
						}
					}

					if (producedTarget != null)
					{
						string exclude = producedTarget;
						_ = Task.Run(() => PruneAudioCache(excludePath: exclude, cleanPartFiles: false), cancellationToken);
						return producedTarget;
					}
				}
				finally
				{
					try { if (File.Exists(copyPart)) File.Delete(copyPart); } catch { }
					try { if (File.Exists(mp3Part)) File.Delete(mp3Part); } catch { }

					bool isStillActive;
					lock (_activeTranscodeLock)
					{
						isStillActive = _activeTranscodeKey != null && _activeTranscodeKey.Equals(basePath, StringComparison.OrdinalIgnoreCase);
						if (isStillActive)
						{
							_activeTranscodeCts?.Dispose();
							_activeTranscodeCts = null;
							_activeTranscodeKey = null;
							_activeTranscodeSourcePath = null;
						}
					}

					if (notifyToast && isStillActive)
					{
						SendAudioTranscodeStatus(
							active: false,
							completed: producedTarget != null,
							progress: producedTarget != null ? 100 : 0);
					}
				}

				return null;
			}
			finally
			{
				fileLock.Release();
			}
		}

		private void PruneAudioCache(string? excludePath = null, bool cleanPartFiles = false)
		{
			try
			{
				if (!Directory.Exists(_audioCacheDir)) return;

				var dirInfo = new DirectoryInfo(_audioCacheDir);
				if (cleanPartFiles)
				{
					foreach (var part in dirInfo.EnumerateFiles("*.part"))
					{
						try { part.Delete(); } catch { }
					}
				}

				var cachedFiles = dirInfo.EnumerateFiles()
					.Where(f => f.Extension.Equals(".mp3", StringComparison.OrdinalIgnoreCase)
						|| f.Extension.Equals(".m4a", StringComparison.OrdinalIgnoreCase)
						|| f.Extension.Equals(".ogg", StringComparison.OrdinalIgnoreCase))
					.OrderBy(f => f.LastWriteTimeUtc)
					.ToList();

				long totalBytes = cachedFiles.Sum(f => f.Length);
				foreach (var file in cachedFiles)
				{
					if (totalBytes <= AudioCacheMaxBytes) break;
					if (excludePath != null && file.FullName.Equals(excludePath, StringComparison.OrdinalIgnoreCase)) continue;

					long len = file.Length;
					try
					{
						file.Delete();
						totalBytes -= len;
					}
					catch { }
				}
			}
			catch { }
		}
	}
}