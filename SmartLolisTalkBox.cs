using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using Panuon.WPF.UI;
using VPet_Simulator.Core;
using VPet_Simulator.Windows.Interface;

namespace VPet.Plugin.SmartLolis
{
    public class SmartLolisTalkBox : TalkBox
    {
        private static readonly TimeSpan VoiceAutoSendDelay = TimeSpan.FromMilliseconds(1400);
        private static readonly TimeSpan VoiceAutoSendTimeout = TimeSpan.FromSeconds(20);

        private readonly SmartLolisPlugin _plugin;
        private readonly Button _btnVoice;
        private HiddenDictationHost _dictationHost;
        private PendingActivitySelection _pendingSelection;
        private PendingItemSelection _pendingItemSelection;
        private SmartLolisScreenshotOverlay _screenshotOverlay;
        private string _lastUserText = "";
        private bool _llmStartedActivity;
        private bool _codingBusy;
        internal bool CanShowEditorComment => IsEnabled && !_codingBusy && !_autoSeeBusy;
        private bool _ownsCodingActivity;
        internal void CodingActivityChanged() { _ownsCodingActivity = false; }
        private bool _isStartingVoiceInput;
        private readonly SmartLolisSpeechInput _speechInput = new();
        private bool _voiceSessionActive;
        private bool _voiceMonitorRunning;
        private string _voiceSessionInitialText = string.Empty;
        private string _lastObservedVoiceText = string.Empty;
        private DateTime _lastVoiceTextChangeUtc = DateTime.MinValue;
        private DateTime _voiceSessionStartedUtc = DateTime.MinValue;
        private readonly string _defaultTalkWatermark;

        public SmartLolisTalkBox(SmartLolisPlugin plugin) : base(plugin)
        {
            _plugin = plugin;
            _btnVoice = InitializeVoiceInputButton();
            _dictationHost = new HiddenDictationHost();
            _defaultTalkWatermark = TextBoxHelper.GetWatermark(tbTalk)?.ToString() ?? string.Empty;
            tbTalk.GotKeyboardFocus += (_, _) => ApplyFocusedTextInputVisualState();
            tbTalk.LostKeyboardFocus += (_, _) => RestoreTextInputVisualState();
            RestoreTextInputVisualState();
            Loaded += (_, _) =>
            {
                _plugin.VoiceOverlayManager?.CleanupNow();
                AttachVoiceButtonOutsideInputFrame();
            };
        }

        public override string APIName => "Smart Lolis";

        public override void Responded(string content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return;

            _lastUserText = content;

            if (TryHandleScreenshotCommand(content))
                return;

            if (TryHandleCommandMode(content))
                return;

            DisplayThink();

            if (!_plugin.PluginSettings.EnableLlm)
            {
                DisplayThinkToSayRnd("LLM is disabled in Smart Lolis Settings.");
                return;
            }

            var llmConfig = _plugin.PluginSettings.GetActiveLlmConfig();
            if (_plugin.PluginSettings.RequiresLlmApiKey() && string.IsNullOrWhiteSpace(llmConfig.ApiKey))
            {
                DisplayThinkToSayRnd($"Set your {_plugin.PluginSettings.LlmProvider ?? "LLM"} API key in Smart Lolis Settings first.");
                return;
            }

            Dispatcher.Invoke(() => IsEnabled = false);

            if (_plugin.PluginSettings.EnableStreaming)
            {
                var streamingSay = new SayInfoWithStream();
                DisplayThinkToSayRnd(streamingSay);

                Task.Run(async () =>
                {
                    try
                    {
                        string fullResponse = await _plugin.LlmService.SendMessageAsync(content, delta =>
                        {
                            string clean = SmartLolisService.StripActionTags(delta);
                            if (!string.IsNullOrWhiteSpace(clean))
                            {
                                streamingSay.UpdateText(clean);
                            }
                        });

                        string finalClean = SmartLolisService.StripActionTags(fullResponse);
                        if (!string.IsNullOrWhiteSpace(finalClean) && finalClean != fullResponse)
                            streamingSay.UpdateAllText(finalClean);
                        streamingSay.FinishGenerate();
                        await ExecuteAfterShopSpeechAsync(EnsureExplicitShopAction(content, fullResponse));

                    }
                    catch (Exception ex)
                    {
                        streamingSay.UpdateAllText("Smart Lolis request failed\n" + ex.Message);
                        streamingSay.FinishGenerate();
                    }
                    finally
                    {
                        Dispatcher.Invoke(() => IsEnabled = true);
                    }
                });
            }
            else
            {
                Task.Run(async () =>
                {
                    try
                    {
                        string response = await _plugin.LlmService.SendMessageAsync(content);
                        string cleanResponse = SmartLolisService.StripActionTags(response);
                        DisplayThinkToSayRnd(string.IsNullOrWhiteSpace(cleanResponse) ? "(No response)" : cleanResponse);
                        await ExecuteAfterShopSpeechAsync(EnsureExplicitShopAction(content, response));

                    }
                    catch (Exception ex)
                    {
                        DisplayThinkToSayRnd("Smart Lolis request failed\n" + ex.Message);
                    }
                    finally
                    {
                        Dispatcher.Invoke(() => IsEnabled = true);
                    }
                });
            }
        }

        public override void Setting()
        {
            _plugin.Setting();
        }

        public void RefreshUiFromSettings()
        {
            if (_btnVoice == null || _plugin?.PluginSettings == null)
                return;

            void Apply()
            {
                bool enabled = _plugin.PluginSettings.EnableVoiceInputButton;
                _btnVoice.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
                _btnVoice.IsHitTestVisible = enabled;
                _btnVoice.IsEnabled = enabled;

                if (!enabled && (_voiceSessionActive || _speechInput.IsActive))
                    StopVoiceInputSession(true);
            }

            if (Dispatcher == null || Dispatcher.CheckAccess())
            {
                Apply();
                return;
            }

            Dispatcher.Invoke(Apply);
        }

        private Button InitializeVoiceInputButton()
        {
            var btnVoice = new Button
            {
                Width = 52,
                Height = 52,
                Margin = new Thickness(0),
                ToolTip = "Voice input",
                Focusable = false,
                IsTabStop = false,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(1.4),
                BorderBrush = new SolidColorBrush(Color.FromRgb(106, 196, 245)),
                Background = Brushes.White,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Content = CreateMicIcon(),
                Template = CreateRoundButtonTemplate()
            };

            btnVoice.PreviewMouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                StartVoiceInput();
            };
            bool enabled = _plugin.PluginSettings.EnableVoiceInputButton;
            btnVoice.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            btnVoice.IsHitTestVisible = enabled;
            btnVoice.IsEnabled = enabled;
            return btnVoice;
        }

        private void AttachVoiceButtonOutsideInputFrame()
        {
            Border inputBorder;
            Thickness hostMargin;

            if (Content is Border directBorder)
            {
                inputBorder = directBorder;
                hostMargin = directBorder.Margin;
            }
            else if (Content is Grid existingWrapper)
            {
                inputBorder = existingWrapper.Children.OfType<Border>().FirstOrDefault();
                if (inputBorder == null)
                    return;

                hostMargin = existingWrapper.Margin;
                if (inputBorder.Parent is Panel oldWrapperPanel)
                    oldWrapperPanel.Children.Remove(inputBorder);

                existingWrapper.Children.Clear();
                Content = null;
            }
            else
                return;

            if (_btnVoice.Parent is Panel oldPanel)
                oldPanel.Children.Remove(_btnVoice);

            RefreshUiFromSettings();

            var wrapper = new Grid
            {
                VerticalAlignment = VerticalAlignment.Top,
                Margin = hostMargin
            };
            wrapper.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            wrapper.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            wrapper.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            inputBorder.Margin = new Thickness(0);
            _btnVoice.Margin = new Thickness(0, 0, 0, 0);
            _btnVoice.BorderBrush = inputBorder.BorderBrush;
            _btnVoice.BorderThickness = inputBorder.BorderThickness;

            void SyncVoiceButtonSize()
            {
                double targetSize = inputBorder.ActualHeight > 1 ? inputBorder.ActualHeight : 38;
                _btnVoice.Width = targetSize;
                _btnVoice.Height = targetSize;
            }

            SyncVoiceButtonSize();
            Grid.SetColumn(_btnVoice, 0);
            Grid.SetColumn(inputBorder, 2);

            Content = null;
            wrapper.Children.Add(_btnVoice);
            wrapper.Children.Add(inputBorder);
            Content = wrapper;
        }

        private async void StartVoiceInput()
        {
            if (_speechInput.IsActive) { _speechInput.Stop(); return; }
            if (_isStartingVoiceInput)
                return;

            if (_voiceSessionActive)
            {
                StopVoiceInputSession(true);
                return;
            }

            if (_plugin.PluginSettings.SttProvider is "Player2" or "OpenAI" or "Groq" or "Vosk")
            {
                try
                {
                    var recording = _speechInput.RecordAsync(_plugin.PluginSettings, UpdateVoiceButtonState);
                    UpdateVoiceButtonState();
                    string text = await recording;
                    if (_plugin.PluginSettings.EnableVoiceInputButton && !string.IsNullOrWhiteSpace(text))
                    {
                        tbTalk.Text = text;
                        btnSend.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    SmartLolisLog.Error("Speech recognition failed.", ex);
                    DisplayThinkToSayRnd("STT: " + ex.Message);
                }
                finally { UpdateVoiceButtonState(); }
                return;
            }

            _isStartingVoiceInput = true;
            UpdateVoiceButtonState();

            try
            {
                PrepareHiddenTextFocus();
                BeginVoiceSessionMonitor();
                await Task.Delay(60);
                SendWinH();
                SmartLolisLog.Info("Windows voice input started from Mic button.");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to start Windows voice input.", ex);
                DisplayThinkToSayRnd("Could not start Windows voice input.");
            }
            finally
            {
                _isStartingVoiceInput = false;
                UpdateVoiceButtonState();
            }
        }

        private void StopVoiceInputSession(bool closeWindowsDictation)
        {
            _speechInput.Cancel();
            closeWindowsDictation &= _voiceSessionActive;
            _voiceSessionActive = false;
            Dispatcher.Invoke(() =>
            {
                CloseDictationHost();
                UpdateVoiceButtonState();
            });

            if (!closeWindowsDictation)
                return;

            try
            {
                SendWinH();
                SmartLolisLog.Info("Windows voice input stopped from Mic button.");
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Failed to stop Windows voice input.", ex);
            }
        }

        private void BeginVoiceSessionMonitor()
        {
            _voiceSessionActive = true;
            UpdateVoiceButtonState();
            _voiceSessionStartedUtc = DateTime.UtcNow;
            _voiceSessionInitialText = Dispatcher.Invoke(() => tbTalk.Text ?? string.Empty);
            _lastObservedVoiceText = _voiceSessionInitialText;
            _lastVoiceTextChangeUtc = DateTime.UtcNow;

            if (_voiceMonitorRunning)
                return;

            _voiceMonitorRunning = true;
            _ = MonitorVoiceInputAsync();
        }

        private async Task MonitorVoiceInputAsync()
        {
            try
            {
                while (_voiceSessionActive)
                {
                    await Task.Delay(250);

                    string currentText = Dispatcher.Invoke(GetCurrentVoiceText);
                    if (!string.Equals(currentText, _lastObservedVoiceText, StringComparison.Ordinal))
                    {
                        _lastObservedVoiceText = currentText;
                        _lastVoiceTextChangeUtc = DateTime.UtcNow;
                        Dispatcher.Invoke(() => tbTalk.Text = currentText);
                    }

                    if (DateTime.UtcNow - _voiceSessionStartedUtc > VoiceAutoSendTimeout)
                    {
                        SmartLolisLog.Info("Voice input auto-send monitor timed out.");
                        _voiceSessionActive = false;
                        Dispatcher.Invoke(() =>
                        {
                            CloseDictationHost();
                            UpdateVoiceButtonState();
                        });
                        break;
                    }

                    if (currentText.Length <= _voiceSessionInitialText.Length)
                        continue;

                    if (DateTime.UtcNow - _lastVoiceTextChangeUtc < VoiceAutoSendDelay)
                        continue;

                    _voiceSessionActive = false;
                    Dispatcher.Invoke(() =>
                    {
                        tbTalk.Text = currentText;
                        CloseDictationHost();
                        UpdateVoiceButtonState();
                        AutoSendVoiceText();
                    });
                    break;
                }
            }
            finally
            {
                _voiceMonitorRunning = false;
                Dispatcher.Invoke(UpdateVoiceButtonState);
            }
        }

        private void AutoSendVoiceText()
        {
            string currentText = tbTalk.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(currentText))
                return;

            if (currentText.Length <= _voiceSessionInitialText.Length)
                return;

            SmartLolisLog.Info("Auto-sending voice-typed message.");
            btnSend.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        private void PrepareHiddenTextFocus()
        {
            Dispatcher.Invoke(() =>
            {
                RestoreTextInputVisualState();
                ShowDictationHost();
            });
        }

        private void RestoreTextInputVisualState()
        {
            tbTalk.CaretBrush = new SolidColorBrush(Color.FromRgb(33, 76, 109));
            tbTalk.ClearValue(TextBox.SelectionBrushProperty);
            tbTalk.SelectionOpacity = 0.4;
            tbTalk.IsReadOnly = false;
            tbTalk.IsEnabled = true;

            if (!_voiceSessionActive && string.IsNullOrWhiteSpace(tbTalk.Text))
                TextBoxHelper.SetWatermark(tbTalk, _defaultTalkWatermark);
        }

        private void ApplyFocusedTextInputVisualState()
        {
            if (_voiceSessionActive || _isStartingVoiceInput)
                return;

            tbTalk.CaretBrush = new SolidColorBrush(Color.FromRgb(33, 76, 109));
            tbTalk.ClearValue(TextBox.SelectionBrushProperty);
            tbTalk.SelectionOpacity = 0.4;
            TextBoxHelper.SetWatermark(tbTalk, string.Empty);
        }

        private void ShowDictationHost()
        {
            Point screenPoint = tbTalk.PointToScreen(new Point(24, tbTalk.ActualHeight / 2));
            double width = tbTalk.ActualWidth <= 1 ? 220 : tbTalk.ActualWidth;
            double height = tbTalk.ActualHeight <= 1 ? 34 : tbTalk.ActualHeight;
            string initialText = tbTalk.Text ?? string.Empty;

            _dictationHost ??= new HiddenDictationHost();
            _dictationHost.ShowAt((int)screenPoint.X, (int)(screenPoint.Y - height / 2), (int)width, (int)height, initialText);
        }

        private string GetCurrentVoiceText()
        {
            if (_dictationHost != null && _dictationHost.Visible)
                return _dictationHost.Text ?? string.Empty;

            return tbTalk.Text ?? string.Empty;
        }

        private void CloseDictationHost()
        {
            _dictationHost?.Hide();
        }

        private void UpdateVoiceButtonState()
        {
            if (_isStartingVoiceInput || _voiceSessionActive || _speechInput.IsActive)
            {
                _btnVoice.Content = CreateMicIcon();
                _btnVoice.ToolTip = _speechInput.IsActive ? (_speechInput.IsRecording ? "Click to finish recording" : "Recognizing speech") : _isStartingVoiceInput ? "Starting voice input" : "Voice input active";
                _btnVoice.Background = new SolidColorBrush(Color.FromRgb(201, 229, 250));
                _btnVoice.BorderBrush = new SolidColorBrush(Color.FromRgb(96, 184, 241));
                return;
            }

            _btnVoice.Content = CreateMicIcon();
            _btnVoice.ToolTip = "Voice input";
            _btnVoice.Background = Brushes.White;
            _btnVoice.BorderBrush = new SolidColorBrush(Color.FromRgb(106, 196, 245));
        }

        private bool TryHandleScreenshotCommand(string content)
        {
            if (!_plugin.PluginSettings.EnableVision)
                return false;

            if (_plugin.PluginSettings.EnableCommandMode && !IsScreenshotTrigger(content))
                return false;

            if (!_plugin.PluginSettings.EnableCommandMode && !IsScreenshotTrigger(content))
                return false;

            if (!IsScreenshotTrigger(content))
                return false;

            if (_screenshotOverlay != null)
                return true;

            StartScreenshotCapture();
            return true;
        }

        private static bool IsScreenshotTrigger(string text)
        {
            string n = NormalizeCommandText(text);
            return ContainsAny(n,
                "сделать скриншот", "сделай скриншот", "скриншот", "снимок экрана",
                "screenshot", "take screenshot", "capture screen", "screen capture",
                "截图", "截屏", "屏幕截图",
                "опиши что видишь", "опиши экран", "describe screen", "describe what you see",
                "что на экране", "what's on screen", "what is on screen");
        }

        private void StartScreenshotCapture()
        {
            if (!_plugin.PluginSettings.EnableLlm)
            {
                SpeakLocalResponse("LLM is disabled in Smart Lolis Settings.");
                return;
            }

            var llmConfig = _plugin.PluginSettings.GetActiveLlmConfig();
            if (_plugin.PluginSettings.RequiresLlmApiKey() && string.IsNullOrWhiteSpace(llmConfig.ApiKey))
            {
                SpeakLocalResponse($"Set your {_plugin.PluginSettings.LlmProvider ?? "LLM"} API key in Smart Lolis Settings first.");
                return;
            }

            Dispatcher.Invoke(() =>
            {
                _screenshotOverlay = new SmartLolisScreenshotOverlay(
                    OnScreenshotCaptured,
                    OnScreenshotCancelled,
                    _plugin.PluginSettings.UiLanguage ?? "en");
                _screenshotOverlay.Show();
            });
        }

        private void OnScreenshotCaptured(string imageBase64)
        {
            Dispatcher.Invoke(() =>
            {
                _screenshotOverlay = null;
                IsEnabled = false;
            });

            string userMessage = _plugin.PluginSettings.UiLanguage switch
            {
                "ru" => "Опиши, что ты видишь на скриншоте, своими словами — кратко и мило, 1-2 предложения.",
                "zh" => "用自己的话简单描述一下截图里有什么，1-2句话，要可爱哦。",
                _ => "Describe what you see on this screenshot in your own words — briefly and cutely, 1-2 sentences."
            };

            if (_plugin.PluginSettings.EnableStreaming)
            {
                var streamingSay = new SayInfoWithStream();
                DisplayThinkToSayRnd(streamingSay);

                Task.Run(async () =>
                {
                    try
                    {
                        string fullResponse = await _plugin.LlmService.SendMessageWithImageAsync(userMessage, imageBase64, delta =>
                        {
                            string clean = SmartLolisService.StripActionTags(delta);
                            if (!string.IsNullOrWhiteSpace(clean))
                                streamingSay.UpdateText(clean);
                        });
                        ExecuteLlmActions(fullResponse);
                        string finalClean = SmartLolisService.StripActionTags(fullResponse);
                        if (!string.IsNullOrWhiteSpace(finalClean) && finalClean != fullResponse)
                            streamingSay.UpdateAllText(finalClean);
                        streamingSay.FinishGenerate();
                    }
                    catch (Exception ex)
                    {
                        streamingSay.UpdateAllText("Smart Lolis vision request failed\n" + ex.Message);
                        streamingSay.FinishGenerate();
                    }
                    finally
                    {
                        Dispatcher.Invoke(() => IsEnabled = true);
                    }
                });
            }
            else
            {
                Task.Run(async () =>
                {
                    try
                    {
                        string response = await _plugin.LlmService.SendMessageWithImageAsync(userMessage, imageBase64);
                        string cleanResponse = SmartLolisService.StripActionTags(response);
                        DisplayThinkToSayRnd(string.IsNullOrWhiteSpace(cleanResponse) ? "(No response)" : cleanResponse);
                        ExecuteLlmActions(response);
                    }
                    catch (Exception ex)
                    {
                        DisplayThinkToSayRnd("Smart Lolis vision request failed\n" + ex.Message);
                    }
                    finally
                    {
                        Dispatcher.Invoke(() => IsEnabled = true);
                    }
                });
            }
        }

        private void OnScreenshotCancelled()
        {
            Dispatcher.Invoke(() =>
            {
                _screenshotOverlay = null;
                SpeakLocalResponse(_plugin.PluginSettings.UiLanguage switch
                {
                    "ru" => "Скриншот отменён.",
                    "zh" => "截图已取消。",
                    _ => "Screenshot cancelled."
                });
            });
        }

        private bool _autoSeeBusy;

        private void ExecuteAutoScreenshot()
        {
            if (_autoSeeBusy)
                return;
            _autoSeeBusy = true;

            Task.Run(async () =>
            {
                try
                {
                    string imageBase64 = CaptureFullScreenPngBase64();
                    if (string.IsNullOrEmpty(imageBase64))
                    {
                        SpeakLocalResponse(_plugin.PluginSettings.UiLanguage switch
                        {
                            "ru" => "Не получилось заглянуть в экран.",
                            "zh" => "我无法查看屏幕了。",
                            _ => "I couldn't take a look at the screen."
                        });
                        return;
                    }

                    string request = _lastUserText;
                    string userMessage = _plugin.PluginSettings.UiLanguage switch
                    {
                        "ru" => $"Вот снимок экрана по твоей просьбе. Запрос пользователя был: \"{request}\". Ответь на него по тому, что видно на снимке — кратко и в своём стиле.",
                        "zh" => $"这是你请求的屏幕截图。用户的请求是：「{request}」。请根据截图中看到的内容回答，简短并保持你的风格。",
                        _ => $"Here is the screen capture you asked for. The user's request was: \"{request}\". Answer it based on what you can see in the capture — briefly and in your style."
                    };

                    if (_plugin.PluginSettings.EnableStreaming)
                    {
                        var streamingSay = new SayInfoWithStream();
                        Dispatcher.Invoke(() => DisplayThinkToSayRnd(streamingSay));

                        string fullResponse = await _plugin.LlmService.SendMessageWithImageAsync(userMessage, imageBase64, delta =>
                        {
                            string clean = SmartLolisService.StripActionTags(delta);
                            if (!string.IsNullOrWhiteSpace(clean))
                                streamingSay.UpdateText(clean);
                        });
                        string finalClean = SmartLolisService.StripActionTags(fullResponse);
                        if (!string.IsNullOrWhiteSpace(finalClean) && finalClean != fullResponse)
                            streamingSay.UpdateAllText(finalClean);
                        streamingSay.FinishGenerate();
                    }
                    else
                    {
                        string response = await _plugin.LlmService.SendMessageWithImageAsync(userMessage, imageBase64);
                        string cleanResponse = SmartLolisService.StripActionTags(response);
                        DisplayThinkToSayRnd(string.IsNullOrWhiteSpace(cleanResponse) ? "(No response)" : cleanResponse);
                    }

                    SmartLolisLog.Info("Jarvis vision: automatic screen look completed.");
                }
                catch (Exception ex)
                {
                    SmartLolisLog.Error("Jarvis vision: automatic screen look failed.", ex);
                    DisplayThinkToSayRnd("Smart Lolis vision request failed\n" + ex.Message);
                }
                finally
                {
                    _autoSeeBusy = false;
                }
            });
        }

        private static string CaptureFullScreenPngBase64()
        {
            try
            {
                var vs = System.Windows.Forms.SystemInformation.VirtualScreen;
                using var bmp = new System.Drawing.Bitmap(vs.Width, vs.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(vs.Left, vs.Top, 0, 0,
                        new System.Drawing.Size(vs.Width, vs.Height),
                        System.Drawing.CopyPixelOperation.SourceCopy);
                }
                using var ms = new System.IO.MemoryStream();
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                return System.Convert.ToBase64String(ms.ToArray());
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Jarvis vision full-screen capture failed.", ex);
                return null;
            }
        }

        private bool TryHandleCommandMode(string content)
        {
            if (!_plugin.PluginSettings.EnableCommandMode)
            {
                _pendingSelection = null;
                _pendingItemSelection = null;
                return false;
            }
            if (_pendingSelection != null)
            {
                string pendingNormalized = NormalizeCommandText(content);
                if (IsPendingSelectionCancelCommand(pendingNormalized))
                {
                    _pendingSelection = null;
                    SpeakLocalResponse("Okay, canceled the activity choice.");
                    return true;
                }

                if (TryResolvePendingSelection(content, pendingNormalized))
                    return true;
            }

            if (_pendingItemSelection != null)
            {
                string pendingNormalized = NormalizeCommandText(content);
                if (IsPendingSelectionCancelCommand(pendingNormalized))
                {
                    _pendingItemSelection = null;
                    SpeakLocalResponse("Okay, canceled the item choice.");
                    return true;
                }

                if (!ContainsItemIntent(pendingNormalized) && FindFoodMatch(content, _pendingItemSelection.Options) == null &&
                    !new[] { "любой", "любая", "первый", "any", "random" }.Contains(content.Trim().ToLowerInvariant()))
                {
                    _pendingItemSelection = null;
                    return false;
                }
                if (TryResolvePendingItemSelection(content, pendingNormalized))
                    return true;
            }

            if (!_plugin.PluginSettings.EnableCommandMode)
                return false;

            string commandText;
            if (!TryExtractCommandText(content, out commandText))
            {
                if (IsLikelyQuestion(content))
                    return false;

                string rawNormalized = NormalizeCommandText(content);
                if (!LooksLikeDirectCommand(rawNormalized))
                    return false;

                commandText = content;
            }

            string normalized = NormalizeCommandText(commandText);
            if (string.IsNullOrWhiteSpace(normalized))
                return false;

            if (ContainsAny(normalized,
                "\u0441\u0442\u043e\u043f",
                "\u043e\u0441\u0442\u0430\u043d\u043e\u0432",
                "\u043f\u0440\u0435\u043a\u0440\u0430\u0442\u0438",
                "\u0445\u0432\u0430\u0442\u0438\u0442",
                "\u043e\u0442\u043c\u0435\u043d\u0438",
                "cancel", "stop"))
            {
                StopCurrentActivity();
                return true;
            }

            if (TryHandleActivityCommand(commandText, normalized, GraphHelper.Work.WorkType.Study))
                return true;

            if (TryHandleActivityCommand(commandText, normalized, GraphHelper.Work.WorkType.Work))
                return true;

            if (TryHandleActivityCommand(commandText, normalized, GraphHelper.Work.WorkType.Play))
                return true;

            if (TryHandleItemCommand(commandText, normalized))
                return true;

            return false;
        }

        private string ShopText(string ru, string en, string zh) => _plugin.PluginSettings.UiLanguage == "ru" ? ru : _plugin.PluginSettings.UiLanguage == "zh" ? zh : en;

        private void ShowShopChoices(List<Food> items)
        {
            SpeakLocalResponse($"Sure. Which {GetItemCategoryLabel(items)} do you want: {string.Join(", ", items.Select(i => i.TranslateName))}?");
        }

        private bool TryHandleItemCommand(string originalText, string normalizedText)
        {
            List<Food> allItems = GetAvailableFoods();
            if (allItems.Count == 0)
                return false;

            if (!ContainsItemIntent(normalizedText))
                return false;

            List<Food> categoryItems = GetItemsForCommand(normalizedText, allItems);
            Food exactMatch = FindFoodMatch(originalText, categoryItems);
            if (exactMatch != null)
            {
                TakeItem(exactMatch);
                return true;
            }

            if (categoryItems.Count == 1)
            {
                TakeItem(categoryItems[0]);
                return true;
            }

            if (categoryItems.Count == 0)
            {
                Food fallbackMatch = FindFoodMatch(originalText, allItems);
                if (fallbackMatch != null)
                {
                    TakeItem(fallbackMatch);
                    return true;
                }

                SpeakLocalResponse("I couldn't find a matching item to buy or use.");
                return true;
            }

            string categoryLabel = GetItemCategoryLabel(categoryItems);
            _pendingItemSelection = new PendingItemSelection(categoryLabel, categoryItems);
            ShowShopChoices(categoryItems);
            return true;
        }

        private bool TryHandleActivityCommand(string originalText, string normalizedText, GraphHelper.Work.WorkType type)
        {
            if (!ContainsActivityKeyword(normalizedText, type))
                return false;

            List<GraphHelper.Work> works = GetAvailableWorks(type);
            if (works.Count == 0)
            {
                SpeakLocalResponse($"I couldn't find any {GetTypeLabel(type)} activities in this build.");
                return true;
            }

            GraphHelper.Work exactMatch = FindWorkMatch(originalText, works);
            if (exactMatch != null)
            {
                StartActivity(exactMatch);
                return true;
            }

            if (works.Count == 1)
            {
                StartActivity(works[0]);
                return true;
            }

            _pendingSelection = new PendingActivitySelection(type, works);
            SpeakLocalResponse($"Sure. Which {GetTypeLabel(type)} do you want: {string.Join(", ", works.Select(w => w.NameTrans))}?");
            return true;
        }

        private bool TryResolvePendingSelection(string originalText, string normalizedText)
        {
            if (_pendingSelection == null)
                return false;

            if (ContainsAny(normalizedText,
                "\u043d\u0435 \u0432\u0430\u0436\u043d\u043e",
                "\u043b\u044e\u0431",
                "any",
                "\u043b\u044e\u0431\u0430\u044f",
                "\u043b\u044e\u0431\u043e\u0439",
                "\u0440\u0430\u043d\u0434\u043e\u043c",
                "random",
                "\u043f\u0435\u0440\u0432"))
            {
                StartActivity(_pendingSelection.Options[0]);
                _pendingSelection = null;
                return true;
            }

            if (ContainsAny(normalizedText,
                "\u043e\u0442\u043c\u0435\u043d\u0430",
                "\u043e\u0442\u043c\u0435\u043d\u0438",
                "cancel",
                "\u043d\u0435 \u043d\u0430\u0434\u043e",
                "\u043d\u0435 \u043d\u0443\u0436\u043d\u043e"))
            {
                _pendingSelection = null;
                SpeakLocalResponse("Okay, command canceled.");
                return true;
            }

            GraphHelper.Work match = FindWorkMatch(originalText, _pendingSelection.Options);
            if (match == null)
            {
                string typeLabel = GetTypeLabel(_pendingSelection.Type);
                SpeakLocalResponse($"I didn't catch the {typeLabel} name. Available: {string.Join(", ", _pendingSelection.Options.Select(w => w.NameTrans))}.");
                return true;
            }

            StartActivity(match);
            _pendingSelection = null;
            return true;
        }

        private bool TryResolvePendingItemSelection(string originalText, string normalizedText)
        {
            if (_pendingItemSelection == null)
                return false;

            if (ContainsAny(normalizedText,
                "\u043d\u0435 \u0432\u0430\u0436\u043d\u043e",
                "\u043b\u044e\u0431",
                "any",
                "\u043b\u044e\u0431\u0430\u044f",
                "\u043b\u044e\u0431\u043e\u0439",
                "\u0440\u0430\u043d\u0434\u043e\u043c",
                "random",
                "\u043f\u0435\u0440\u0432"))
            {
                TakeItem(_pendingItemSelection.Options[0]);
                _pendingItemSelection = null;
                return true;
            }

            if (ContainsAny(normalizedText,
                "\u043e\u0442\u043c\u0435\u043d\u0430",
                "\u043e\u0442\u043c\u0435\u043d\u0438",
                "cancel",
                "\u043d\u0435 \u043d\u0430\u0434\u043e",
                "\u043d\u0435 \u043d\u0443\u0436\u043d\u043e"))
            {
                _pendingItemSelection = null;
                SpeakLocalResponse("Okay, command canceled.");
                return true;
            }

            Food match = FindFoodMatch(originalText, _pendingItemSelection.Options);
            if (match == null)
            {
                ShowShopChoices(_pendingItemSelection.Options);
                return true;
            }

            TakeItem(match);
            _pendingItemSelection = null;
            return true;
        }

        private void StartActivity(GraphHelper.Work work)
        {
            _pendingSelection = null;
            bool started = false;

            _plugin.MW.Dispatcher.Invoke(() =>
            {
                started = _plugin.MW.Main.StartWork(work.Double(_plugin.MW.Set["workmenu"].GetInt("double_" + work.Name, 1)));
            });

            if (started)
            {
                string activitySummary = $"{GetTypeLabel(work.Type)}: {work.NameTrans}";
                _plugin.LlmService?.SetCurrentActivity(activitySummary);
                _plugin.LlmService?.SetRecentAction($"Started {activitySummary}.");
                SpeakLocalResponse($"Okay, starting {work.NameTrans}.");
            }
            else
            {
                _plugin.LlmService?.SetRecentAction($"Tried to start {work.NameTrans}, but the game blocked it.");
                SpeakLocalResponse($"I couldn't start {work.NameTrans}. The game blocked it.");
            }
        }

        private void StopCurrentActivity()
        {
            _pendingSelection = null;
            _pendingItemSelection = null;
            _llmStartedActivity = false;
            bool hadActiveWork = false;

            _plugin.MW.Dispatcher.Invoke(() =>
            {
                hadActiveWork = _plugin.MW.Main.State == Main.WorkingState.Work;
                _plugin.MW.Main.WorkTimer.Stop(reason: WorkTimer.FinishWorkInfo.StopReason.MenualStop);
            });

            if (hadActiveWork)
            {
                _plugin.LlmService?.ClearCurrentActivity();
                _plugin.LlmService?.SetRecentAction("Stopped the current activity.");
            }
            else
            {
                _plugin.LlmService?.SetRecentAction("Tried to stop an activity, but nothing was running.");
            }

            SpeakLocalResponse(hadActiveWork
                ? "Okay, stopping the current activity."
                : "Nothing is running right now.");
        }

        private void SpeakLocalResponse(string text)
        {
            DisplayThinkToSayRnd(text);
        }

        private void ExecuteLlmActions(string llmResponse)
        {
            var actions = SmartLolisService.ExtractActions(llmResponse);
            if (actions.Count == 0)
                return;

            foreach (var action in actions)
            {
                if (action.Type == LlmActionType.Offer)
                {
                    Dispatcher.Invoke(() =>
                    {
                        var matches = GetAvailableFoods().Where(f => string.Equals(f.TranslateName?.Trim(), action.Name, StringComparison.OrdinalIgnoreCase) || string.Equals(f.Name?.Trim(), action.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                        if (matches.Count != 1)
                        {
                            SmartLolisLog.Info("Shop offer rejected: item unavailable or ambiguous.");
                            SpeakLocalResponse(ShopText("Такого товара не нашла в магазине. Назови настоящий товар.", "That item is not available in the shop. Please name an actual item.", "商店中未找到该商品，请指定实际商品。"));
                            return;
                        }
                        TakeItem(matches[0], false);
                    });
                    continue;
                }
                if (action.Type == LlmActionType.Implement)
                {
                    if (_plugin.PluginSettings.EnableCoding) ExecuteCodingTask(_lastUserText);
                    continue;
                }
                if (action.Type == LlmActionType.Draw)
                {
                    if (!_plugin.PluginSettings.EnableImageGeneration)
                        continue;
                    if (_plugin.PluginSettings.EnableSelfManagement && !_llmStartedActivity)
                    {
                        var drawWork = FindDrawingWork();
                        if (drawWork != null)
                            StartLlmActivity(drawWork);
                    }
                    ExecuteDrawAction(action.Name);
                    continue;
                }

                if (action.Type == LlmActionType.Code || action.Type == LlmActionType.Project)
                {
                    if (!_plugin.PluginSettings.EnableCoding) continue;
                    try
                    {
                        _plugin.OpenCodingEditor(action.Type == LlmActionType.Project);
                        SpeakLocalResponse(_plugin.PluginSettings.UiLanguage switch { "ru" => "Открываю VS Code.", "zh" => "正在打开 VS Code。", _ => "Opening VS Code." });
                    }
                    catch (Exception ex)
                    {
                        SmartLolisLog.Error("VS Code launch failed.", ex);
                        SpeakLocalResponse(ex.Message);
                    }
                    continue;
                }

                if (action.Type == LlmActionType.Open)
                {
                    if (!_plugin.PluginSettings.EnablePcControl)
                        continue;
                    SmartLolisPcControl.TryOpen(action.Name);
                    continue;
                }

                if (action.Type == LlmActionType.See)
                {
                    if (!_plugin.PluginSettings.EnableVision || !_plugin.PluginSettings.VisionAutoMode)
                        continue;
                    ExecuteAutoScreenshot();
                    continue;
                }

                if (!_plugin.PluginSettings.EnableSelfManagement)
                    continue;

                if (action.Type == LlmActionType.Stop)
                {
                    if (_llmStartedActivity)
                    {
                        StopCurrentActivity();
                        SmartLolisLog.Info("LLM action: stopped its own activity.");
                    }
                    else
                    {
                        bool isWorking = false;
                        Dispatcher.Invoke(() => { isWorking = _plugin.MW.Main.State == Main.WorkingState.Work; });
                        if (isWorking)
                            SmartLolisLog.Info("LLM action: tried to stop activity, but it was user-started. Ignoring.");
                    }
                    continue;
                }

                if (action.Type == LlmActionType.Start)
                {
                    GraphHelper.Work match = FindWorkByLlmName(action.Name);
                    if (match != null)
                    {
                        StartLlmActivity(match);
                        SmartLolisLog.Info($"LLM action: started activity '{match.NameTrans}'.");
                    }
                    else
                    {
                        SmartLolisLog.Info($"LLM action: could not find activity matching '{action.Name}'.");
                    }
                }
            }
        }

        private void ExecuteDrawAction(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt))
                return;

            SmartLolisLog.Info($"LLM action: draw '{prompt}'.");

            Task.Run(async () =>
            {
                await Task.Delay(2000);

                string uiLang = _plugin.PluginSettings.UiLanguage ?? "en";
                string drawTitle = uiLang switch
                {
                    "ru" => "Рисую...",
                    "zh" => "正在绘画...",
                    _ => "Drawing..."
                };

                SmartLolisImageWindow window = null;

                await Dispatcher.InvokeAsync(() =>
                {
                    foreach (Window w in Application.Current.Windows)
                    {
                        if (w is SmartLolisImageWindow existing)
                        {
                            existing.Close();
                            break;
                        }
                    }

                    window = new SmartLolisImageWindow(drawTitle, prompt);
                    window.Show();
                });

                try
                {
                    var imageService = new SmartLolisImageGenService(_plugin.PluginSettings);
                    string base64 = await imageService.GenerateImageAsync(prompt);
                    Dispatcher.Invoke(() =>
                    {
                        if (window != null && window.IsVisible)
                            window.ShowImage(base64);
                    });
                }
                catch (Exception ex)
                {
                    SmartLolisLog.Error("Image generation failed.", ex);
                    Dispatcher.Invoke(() =>
                    {
                        if (window != null && window.IsVisible)
                            window.ShowError(ex.Message);
                    });
                }
            });
        }

        private void ExecuteCodingTask(string request)
        {
            Dispatcher.Invoke(() =>
            {
                string T(string ru, string en, string zh) => _plugin.PluginSettings.UiLanguage == "ru" ? ru : _plugin.PluginSettings.UiLanguage == "zh" ? zh : en;
                if (_codingBusy) { SpeakLocalResponse(T("Задание уже выполняется.", "A coding task is already running.", "编程任务正在运行。")); return; }
                bool useActivity = _plugin.PluginSettings.EnableCodingActivity;
                var work = _plugin.MW.Core.Graph.GraphConfig.Works.FirstOrDefault(w => w.Type == GraphHelper.Work.WorkType.Work && new[] { "copywrit", "копирайт", "文案" }.Any(k => ((w.Name ?? "") + " " + (w.NameTrans ?? "")).Contains(k, StringComparison.OrdinalIgnoreCase)));
                if (!string.IsNullOrEmpty(_plugin.PluginSettings.CodingActivityName))
                    work = _plugin.MW.Core.Graph.GraphConfig.Works.FirstOrDefault(w => w.Name == _plugin.PluginSettings.CodingActivityName);
                try
                {
                    SmartLolisCodingTask.CheckFolder(_plugin.PluginSettings.CodingProjectFolder);
                    if (SmartLolisCodingTask.FindCli() == null) throw new InvalidOperationException(T("Установи расширение Kilo Code.", "Install the Kilo Code extension.", "请安装 Kilo Code 扩展。"));
                    var selected = _plugin.PluginSettings.GetActiveLlmConfig();
                    if (_plugin.PluginSettings.IsPlayer2) throw new InvalidOperationException(T("Player2 выбирает модель в приложении и не поддерживается мостом Kilo для вайб-кодинга. Выбери другой LLM-провайдер.", "Player2 app-selected models are not supported by the Kilo coding bridge. Select another LLM provider.", "Kilo 编程桥接不支持 Player2 应用选择的模型，请选择其他 LLM 提供商。"));
                    var codingModel = new LlmProviderConfig { ApiUrl = selected.ApiUrl, ApiKey = selected.ApiKey, Model = selected.Model };
                    SmartLolisCodingTask.BuildModelConfig(codingModel);
                    if (useActivity && work == null) throw new InvalidOperationException(T("Выбранное занятие не найдено. Выбери занятие в настройках вайб-кодинга.", "Selected activity not found. Choose an activity in Vibe coding settings.", "未找到所选活动，请在编程设置中选择活动。"));
                    if (useActivity && _plugin.MW.Main.State == Main.WorkingState.Work) throw new InvalidOperationException(T("Сначала заверши текущее занятие питомца.", "Finish the pet's current activity first.", "请先结束宠物当前的活动。"));
                    var confirm = new SmartLolisConfirmDialog(null,
                        T("Задание Kilo Code", "Kilo Code task", "Kilo Code 任务"),
                        T("Создать новые файлы? Используется текущая модель Smart Lolis (нужна поддержка инструментов). Возможны расходы. Существующие файлы не меняются; команды запрещены.\n", "Create new files using the current Smart Lolis model (tool support required)? Usage may cost money. Existing files stay untouched; commands are denied.\n", "使用当前 Smart Lolis 模型创建新文件（需支持工具调用）？可能产生费用，不修改已有文件或执行命令。\n") + codingModel.Model + "\n" + _plugin.PluginSettings.CodingProjectFolder + "\n\n" + request,
                        T("Создать", "Create", "创建"), T("Отмена", "Cancel", "取消"));
                    if (confirm.ShowDialog() != true) return;
                    string folder = _plugin.PluginSettings.CodingProjectFolder;
                    _plugin.OpenCodingEditor(true);
                    if (useActivity)
                    {
                        bool started = _plugin.MW.Main.StartWork(work.Double(_plugin.MW.Set["workmenu"].GetInt("double_" + work.Name, 1)));
                        if (!started) throw new InvalidOperationException(T("Игра не разрешила начать выбранное занятие.", "The game did not allow the selected activity to start.", "游戏不允许开始所选活动。"));
                    }
                    _codingBusy = true;
                    _ownsCodingActivity = useActivity;
                    if (useActivity) _plugin.LlmService?.SetCurrentActivity((work.NameTrans ?? work.Name) + ": coding task");
                    SpeakLocalResponse(useActivity
                        ? T("Приступаю к занятию и создаю файлы.", "Starting my activity and creating the files.", "开始活动并创建文件。")
                        : T("Приступаю к созданию файлов.", "Starting to create the files.", "开始创建文件。"));
                    _ = Run();
                    async Task Run()
                    {
                        string completion = null;
                        try
                        {
                            using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromMinutes(5));
                            var files = await SmartLolisCodingTask.RunAsync(folder, request, codingModel, timeout.Token, phase =>
                            {
                                Dispatcher.Invoke(() =>
                                {
                                    string label = phase switch
                                    {
                                        "file-prepared" => T("Файл подготовлен во временной папке.", "File prepared in the staging folder.", "已在暂存文件夹中准备文件。"),
                                        "staging-read" => T("Kilo прочитал данные во временной папке.", "Kilo read the staging folder.", "Kilo 已读取暂存文件夹。"),
                                        "importing" => T("Переношу новые файлы в проект…", "Importing new files into the project…", "正在将新文件导入项目…"),
                                        _ => T("Kilo работает над заданием…", "Kilo is working on the task…", "Kilo 正在处理任务…")
                                    };
                                    SmartLolisLog.Info("Coding phase: " + phase);
                                    if (_ownsCodingActivity) _plugin.LlmService?.SetCurrentActivity(label);
                                });
                            });
                            try { SmartLolisVsCode.ShowFiles(folder, files); }
                            catch (Exception editorError)
                            {
                                SmartLolisLog.Error("Files created, but could not open code tabs in VS Code.", editorError);
                            }
                            SmartLolisLog.Info("Coding task completed. Created files: " + string.Join(", ", files));
                            completion = T("Готово! Файлы написаны, можешь посмотреть код в VS Code.", "Done! The files are ready. You can view the code in VS Code.", "完成啦！文件已写好，可以在 VS Code 中查看代码。");
                        }
                        catch (Exception ex)
                        {
                            SmartLolisLog.Error("Kilo coding task failed.", ex);
                            completion = T("Не получилось закончить файлы. Подробности в журнале.", "I couldn't finish the files. Details are in the log.", "未能完成文件，详情请查看日志。");
                        }
                        finally
                        {
                            Dispatcher.Invoke(() =>
                            {
                                try
                                {
                                    if (_ownsCodingActivity && _plugin.MW.Main.State == Main.WorkingState.Work)
                                    {
                                        _plugin.MW.Main.WorkTimer.Stop(reason: WorkTimer.FinishWorkInfo.StopReason.MenualStop);
                                        SmartLolisLog.Info("Coding task: Copywriting activity stopped.");
                                    }
                                    if (useActivity && _plugin.MW.Main.State != Main.WorkingState.Work) _plugin.LlmService?.ClearCurrentActivity();
                                }
                                catch (Exception stopError) { SmartLolisLog.Error("Could not finish coding activity.", stopError); }
                                finally
                                {
                                    _ownsCodingActivity = false;
                                    _codingBusy = false;
                                    if (!string.IsNullOrWhiteSpace(completion))
                                        Dispatcher.BeginInvoke(new Action(() => SpeakLocalResponse(completion)), System.Windows.Threading.DispatcherPriority.Background);
                                }
                            });
                        }
                    }
                }
                catch (Exception ex) { SpeakLocalResponse(ex.Message); }
            });
        }

        private void StartLlmActivity(GraphHelper.Work work)
        {
            _pendingSelection = null;
            bool started = false;

            _plugin.MW.Dispatcher.Invoke(() =>
            {
                started = _plugin.MW.Main.StartWork(work.Double(_plugin.MW.Set["workmenu"].GetInt("double_" + work.Name, 1)));
            });

            if (started)
            {
                _llmStartedActivity = true;
                string activitySummary = $"{GetTypeLabel(work.Type)}: {work.NameTrans}";
                _plugin.LlmService?.SetCurrentActivity(activitySummary);
                _plugin.LlmService?.SetRecentAction($"LLM started {activitySummary}.");
            }
            else
            {
                _plugin.LlmService?.SetRecentAction($"LLM tried to start {work.NameTrans}, but the game blocked it.");
            }
        }

        private GraphHelper.Work FindWorkByLlmName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            var allWorks = _plugin.MW.Core.Graph.GraphConfig.Works;
            if (allWorks == null || allWorks.Count == 0)
                return null;

            string normalized = NormalizeCommandText(name);

            foreach (var w in allWorks)
            {
                if (string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(w.NameTrans, name, StringComparison.OrdinalIgnoreCase))
                    return w;
            }

            foreach (var w in allWorks)
            {
                if (NormalizeCommandText(w.Name).Contains(normalized, StringComparison.Ordinal) ||
                    NormalizeCommandText(w.NameTrans).Contains(normalized, StringComparison.Ordinal))
                    return w;
            }

            foreach (var w in allWorks)
            {
                if (normalized.Contains(NormalizeCommandText(w.Name), StringComparison.Ordinal) ||
                    normalized.Contains(NormalizeCommandText(w.NameTrans), StringComparison.Ordinal))
                    return w;
            }

            return FindWorkMatch(name, allWorks);
        }

        private GraphHelper.Work FindDrawingWork()
        {
            var allWorks = _plugin.MW.Core.Graph.GraphConfig.Works;
            if (allWorks == null || allWorks.Count == 0)
                return null;

            string[] drawKeywords = { "draw", "drawing", "paint", "painting", "art",
                "рисов", "рисун", "живопис",
                "画画", "绘画", "绘图", "素描" };

            foreach (var w in allWorks)
            {
                string nameLower = (w.Name ?? "").ToLowerInvariant();
                string transLower = (w.NameTrans ?? "").ToLowerInvariant();
                foreach (var kw in drawKeywords)
                {
                    if (nameLower.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                        transLower.Contains(kw, StringComparison.OrdinalIgnoreCase))
                        return w;
                }
            }

            return FindWorkByLlmName("drawing");
        }

        public void DisplayInitiativeMessage(string text)
        {
            DisplayThinkToSayRnd(text);
        }

        public void ClearLlmStartedActivity()
        {
            _llmStartedActivity = false;
        }

        private List<GraphHelper.Work> GetAvailableWorks(GraphHelper.Work.WorkType type)
        {
            return _plugin.MW.Core.Graph.GraphConfig.Works
                .Where(w => w.Type == type)
                .ToList();
        }

        private List<Food> GetAvailableFoods()
        {
            return _plugin.MW.Foods?
                .Where(item => item != null && item.CanUse)
                .ToList() ?? new List<Food>();
        }

        private List<Food> GetItemsForCommand(string normalizedText, List<Food> allItems)
        {
            bool wantsDrink = ContainsAny(normalizedText,
                "\u043d\u0430\u043f\u043e\u0438",
                "\u043f\u043e\u043f\u0438\u0442\u044c",
                "\u0434\u0430\u0439 \u0432\u043e\u0434\u0443",
                "drink", "water",
                "\u0432\u043e\u0434\u0430",
                "\u043d\u0430\u043f\u0438\u0442\u043e\u043a",
                "\u043f\u0438\u0442\u044c",
                "\u0432\u044b\u043f\u0438\u0442\u044c",
                "\u559D", "\u559D\u6C34", "\u6C34", "\u996E\u6599", "\u996E\u7528");
            bool wantsMedicine = ContainsAny(normalizedText,
                "\u0434\u0430\u0439 \u043b\u0435\u043a\u0430\u0440",
                "\u043b\u0435\u0447\u0438",
                "medicine", "med", "drug", "heal",
                "\u043b\u0435\u043a\u0430\u0440\u0441\u0442\u0432",
                "\u836F", "\u5403\u836F", "\u7528\u836F", "\u6CBB\u7597");
            bool wantsGift = ContainsAny(normalizedText,
                "\u0434\u0430\u0439 \u043f\u043e\u0434\u0430\u0440\u043e\u043a",
                "gift", "present",
                "\u043f\u043e\u0434\u0430\u0440\u043e\u043a",
                "\u793C\u7269", "\u9001\u793C");
            bool wantsFood = ContainsAny(normalizedText,
                "\u043f\u043e\u043a\u043e\u0440\u043c\u0438",
                "\u0434\u0430\u0439 \u0435\u0434\u0443",
                "\u043f\u043e\u0435\u0441\u0442\u044c",
                "food", "meal", "snack",
                "\u0435\u0434\u0430",
                "\u043a\u0443\u0448\u0430\u0442\u044c",
                "\u043f\u043e\u0435\u0441\u0442\u044c",
                "\u5582", "\u5582\u5979", "\u5403\u7684", "\u98DF\u7269", "\u96F6\u98DF");

            if (wantsDrink)
                return allItems.Where(i => i.Type == Food.FoodType.Drink).ToList();

            if (wantsMedicine)
                return allItems.Where(i => i.Type == Food.FoodType.Drug || i.Type == Food.FoodType.Functional).ToList();

            if (wantsGift)
                return allItems.Where(i => i.Type == Food.FoodType.Gift).ToList();

            if (wantsFood)
            {
                return allItems.Where(i =>
                    i.Type == Food.FoodType.Food ||
                    i.Type == Food.FoodType.Meal ||
                    i.Type == Food.FoodType.Snack).ToList();
            }

            return allItems;
        }

        private void TakeItem(Food item, bool directCommand = true)
        {
            _pendingItemSelection = null;
            string error = null;
            bool success = false;

            _plugin.MW.Dispatcher.Invoke(() =>
            {
                if (_plugin.MW.Set.EnableFunction)
                {
                    if (item.Price < 0 || item.Price > _plugin.MW.Core.Save.Money)
                    {
                        error = $"INSUFFICIENT_FUNDS: item={item.TranslateName}; price={item.Price}; balance={_plugin.MW.Core.Save.Money}. The shop is open. No purchase was made because there is not enough money.";
                        return;
                    }

                    if (_plugin.MW.HashCheck && item.IsOverLoad())
                    {
                        error = $"The game refused {item.TranslateName} because the item looks unsafe.";
                        return;
                    }

                    double moneyBefore = _plugin.MW.Core.Save.Money;
                    _plugin.MW.Core.Save.Money -= item.Price;
                    try { _plugin.MW.TakeItem(item); }
                    catch (Exception ex)
                    {
                        _plugin.MW.Core.Save.Money = moneyBefore;
                        SmartLolisLog.Error("Shop item application failed; payment restored.", ex);
                        error = ShopText("Не удалось применить товар. Оплата возвращена.", "Could not use the item. Payment restored.", "无法使用商品，费用已退还。");
                        return;
                    }
                }

                _plugin.MW.TakeItemHandle(item, 1, "smartlolis");
                string foodGraph = item.GetGraph();
                var animation = _plugin.MW.Core.Graph.FindGraph(foodGraph, GraphInfo.AnimatType.Single, _plugin.MW.Core.Save.Mode);
                SmartLolisLog.Info($"Shop animation: item={item.Name}, graph={foodGraph}, available={animation != null}, image={item.ImageSource != null}");
                if (animation != null)
                {
                    // Use the actual item animation directly; DisplayFoodAnimation's global
                    // showeatanm flag can remain false after another animation interrupts it.
                    _plugin.MW.Main.Display(foodGraph, item.ImageSource, () =>
                    {
                        SmartLolisLog.Info("Shop animation completed: " + foodGraph);
                        _plugin.MW.Main.DisplayToNomal();
                    });
                }
                else
                    SmartLolisLog.Info("Shop: this pet has no animation for the item's graph in its current mode.");
                success = true;
            });

            if (success)
            {
                _plugin.LlmService?.SetRecentAction($"Used item: {item.TranslateName}.");
                SmartLolisLog.Info("Shop item use completed: " + item.Name);
                if (directCommand) SpeakShopResponse($"Okay, taking {item.TranslateName}.");
                else DescribeShopResult($"Successfully paid {item.Price} and used {item.TranslateName}.", ShopText("Готово, использую: ", "Done, using: ", "已使用：") + item.TranslateName);
            }
            else
            {
                _plugin.LlmService?.SetRecentAction(error ?? $"Failed to use item: {item.TranslateName}.");
                string fallback = error?.StartsWith("INSUFFICIENT_FUNDS:", StringComparison.Ordinal) == true
                    ? ShopText("На ", "We don't have enough money for ", "钱不够买 ") + item.TranslateName + ShopText(" пока не хватает денег.", ".", "。")
                    : ShopText("Не получилось взять ", "Couldn't get ", "未能购买 ") + item.TranslateName;
                DescribeShopResult(error ?? $"Failed to use {item.TranslateName}.", fallback);
            }
        }

        private string EnsureExplicitShopAction(string userRequest, string response)
        {
            var actions = SmartLolisService.ExtractActions(response);
            if (actions.Count > 0) return response;
            // Only a direct purchase request with an unambiguous real item may
            // recover a missing LLM tag. Never infer purchases from assistant prose.
            if (!System.Text.RegularExpressions.Regex.IsMatch(userRequest ?? "", @"^\s*(?:пожалуйста\s+)?(?:купи|купить|покупай|buy|purchase|买|购买)(?:\s|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                SmartLolisLog.Info("LLM reply contains no executable shop action.");
                return response;
            }
            Food item = null;
            Dispatcher.Invoke(() => item = FindFoodMatch(userRequest, GetAvailableFoods()));
            if (item == null) return response;
            string name = item.Name;
            if (string.IsNullOrWhiteSpace(name) || name.Contains(']')) return response;
            SmartLolisLog.Info("Shop: recovered missing action for explicit user purchase: " + name);
            return response + " [action:offer:" + name + "]";
        }

        private async Task ExecuteAfterShopSpeechAsync(string response)
        {
            bool shopping = SmartLolisService.ExtractActions(response).Any(a => a.Type == LlmActionType.Offer);
            if (!shopping) { ExecuteLlmActions(response); return; }
            SmartLolisLog.Info("Shop action queued until speech completes.");
            var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Action onEnd = () => ended.TrySetResult(true);
            Dispatcher.Invoke(() => _plugin.MW.Main.MsgBar.EndAction += onEnd);
            try
            {
                // EndAction fires after the speech bubble closes; a queued SayRnd
                // must finish before the item animation is allowed to start.
                if (await Task.WhenAny(ended.Task, Task.Delay(TimeSpan.FromSeconds(90))) != ended.Task)
                {
                    SmartLolisLog.Info("Shop action skipped: speech did not finish within 90 seconds.");
                    return;
                }
                EndThinkingWithoutSpeechAnimation(() => ExecuteLlmActions(response));
            }
            finally { Dispatcher.Invoke(() => _plugin.MW.Main.MsgBar.EndAction -= onEnd); }
        }

        private void EndThinkingWithoutSpeechAnimation(Action next)
        {
            Dispatcher.Invoke(() =>
            {
                if (_plugin.MW.Main.DisplayType.Name == "think")
                {
                    var endings = _plugin.MW.Core.Graph.FindGraphs("think", GraphInfo.AnimatType.C_End, _plugin.MW.Core.Save.Mode);
                    if (endings.Count > 0)
                    {
                        _plugin.MW.Main.Display(endings[0], () => Dispatcher.Invoke(() =>
                        {
                            _plugin.MW.Main.DisplayToNomal();
                            next();
                        }));
                        return;
                    }
                    _plugin.MW.Main.DisplayToNomal();
                }
                next();
            });
        }

        private void SpeakShopResponse(string text)
        {
            // No random speech animation: it would replace the item's hold/eat animation.
            Dispatcher.Invoke(() => _plugin.MW.Main.Say(text));
        }

        private async void DescribeShopResult(string result, string fallback)
        {
            try
            {
                if (!_plugin.PluginSettings.EnableLlm) { SpeakShopResponse(fallback); return; }
                string response = await _plugin.LlmService.DescribeShopResultAsync(result + " Reply language: " + _plugin.PluginSettings.UiLanguage);
                SpeakShopResponse(string.IsNullOrWhiteSpace(response) ? fallback : response);
            }
            catch (Exception ex)
            {
                SmartLolisLog.Error("Shop result narration failed.", ex);
                SpeakShopResponse(fallback);
            }
        }

        private static GraphHelper.Work FindWorkMatch(string text, IEnumerable<GraphHelper.Work> works)
        {
            string normalizedInput = NormalizeCommandText(text);
            var ranked = works
                .Select(w => new
                {
                    Work = w,
                    Score = GetWorkMatchScore(normalizedInput, w)
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ToList();

            return ranked.FirstOrDefault()?.Work;
        }

        private static int GetWorkMatchScore(string normalizedInput, GraphHelper.Work work)
        {
            int score = 0;
            foreach (string candidate in GetWorkMatchCandidates(work))
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                string normalizedCandidate = NormalizeCommandText(candidate);
                if (normalizedInput == normalizedCandidate)
                    score = Math.Max(score, 100);
                else if (normalizedInput.Contains(normalizedCandidate, StringComparison.Ordinal))
                    score = Math.Max(score, 80);
                else if (normalizedCandidate.Contains(normalizedInput, StringComparison.Ordinal))
                    score = Math.Max(score, 60);
                else
                {
                    foreach (string token in normalizedCandidate.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (token.Length >= 3 && normalizedInput.Contains(token, StringComparison.Ordinal))
                            score = Math.Max(score, 40);
                    }
                }
            }

            return score;
        }

        private static IEnumerable<string> GetWorkMatchCandidates(GraphHelper.Work work)
        {
            yield return work.Name;
            yield return work.NameTrans;
            yield return work.Graph;
        }

        private static Food FindFoodMatch(string text, IEnumerable<Food> foods)
        {
            string normalizedInput = NormalizeCommandText(text);
            var ranked = foods
                .Select(item => new
                {
                    Item = item,
                    Score = GetFoodMatchScore(normalizedInput, item)
                })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ToList();

            if (ranked.Count > 1 && ranked[0].Score == ranked[1].Score) return null;
            return ranked.FirstOrDefault()?.Item;
        }

        private static int GetFoodMatchScore(string normalizedInput, Food item)
        {
            int score = 0;
            foreach (string candidate in GetFoodMatchCandidates(item))
            {
                if (string.IsNullOrWhiteSpace(candidate))
                    continue;

                string normalizedCandidate = NormalizeCommandText(candidate);
                if (normalizedInput == normalizedCandidate)
                    score = Math.Max(score, 100);
                else if (normalizedInput.Contains(normalizedCandidate, StringComparison.Ordinal))
                    score = Math.Max(score, 80);
                else if (normalizedCandidate.Contains(normalizedInput, StringComparison.Ordinal))
                    score = Math.Max(score, 60);
                else
                {
                    foreach (string token in normalizedCandidate.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (token.Length >= 3 && normalizedInput.Contains(token, StringComparison.Ordinal))
                            score = Math.Max(score, 40);
                    }
                }
            }

            return score;
        }

        private static IEnumerable<string> GetFoodMatchCandidates(Food item)
        {
            yield return item.Name;
            yield return item.TranslateName;
            yield return item.Type.ToString();
        }

        private static bool ContainsActivityKeyword(string normalizedText, GraphHelper.Work.WorkType type)
        {
            return type switch
            {
                GraphHelper.Work.WorkType.Study => ContainsAny(normalizedText,
                    "\u0443\u0447\u0435\u0431",
                    "\u0443\u0447\u0438\u0441\u044c",
                    "\u0437\u0430\u0439\u043c\u0438\u0441\u044c \u0443\u0447\u0435\u0431",
                    "\u0437\u0430\u0439\u043c\u0438\u0441\u044c \u0443\u0447\u0451\u0431",
                    "learn", "study", "studying",
                    "\u5B66\u4E60", "\u53BB\u5B66\u4E60", "\u8BFB\u4E66", "\u4E0A\u8BFE"),
                GraphHelper.Work.WorkType.Work => ContainsAny(normalizedText,
                    "\u0440\u0430\u0431\u043e\u0442",
                    "\u0437\u0430\u0439\u043c\u0438\u0441\u044c \u0440\u0430\u0431\u043e\u0442",
                    "\u0438\u0434\u0438 \u0440\u0430\u0431\u043e\u0442",
                    "job", "work", "working",
                    "\u5DE5\u4F5C", "\u53BB\u5DE5\u4F5C", "\u4E0A\u73ED", "\u6253\u5DE5"),
                GraphHelper.Work.WorkType.Play => ContainsAny(normalizedText,
                    "\u0438\u0433\u0440",
                    "\u043f\u043e\u0438\u0433\u0440\u0430\u0439",
                    "\u043e\u0442\u0434\u043e\u0445\u043d\u0438",
                    "\u043f\u043e\u0433\u0443\u043b\u044f\u0439",
                    "play", "fun", "relax",
                    "\u73A9", "\u53BB\u73A9", "\u73A9\u800D", "\u4F11\u606F"),
                _ => false
            };
        }

        private static bool ContainsItemIntent(string normalizedText)
        {
            return ContainsAny(normalizedText,
                "\u043a\u0443\u043f\u0438",
                "\u0432\u0437\u044f\u0442\u044c",
                "\u0432\u043e\u0437\u044c\u043c\u0438",
                "\u0438\u0441\u043f\u043e\u043b\u044c\u0437",
                "\u0434\u0430\u0439",
                "\u043f\u043e\u0434\u0430\u0439",
                "\u043f\u043e\u043a\u043e\u0440\u043c\u0438",
                "\u043f\u043e\u0435\u0441\u0442\u044c",
                "\u043d\u0430\u043a\u043e\u0440\u043c\u0438",
                "\u043d\u0430\u043f\u043e\u0438",
                "\u043f\u0438\u0442\u044c",
                "\u0432\u044b\u043f\u0438\u0442\u044c",
                "\u0435\u0434\u0430", "\u0432\u043e\u0434\u0430",
                "food", "drink", "gift", "buy", "use", "feed",
                "\u4E70", "\u8D2D\u4E70", "\u4F7F\u7528", "\u7ED9\u5979", "\u5582", "\u5582\u5979", "\u559D", "\u559D\u6C34", "\u836F", "\u793C\u7269");
        }

        private static bool LooksLikeDirectCommand(string normalizedText)
        {
            if (string.IsNullOrWhiteSpace(normalizedText))
                return false;

            return ContainsAny(normalizedText,
                "\u0437\u0430\u0439\u043c\u0438\u0441\u044c",
                "\u0438\u0434\u0438",
                "\u043d\u0430\u0447\u043d\u0438",
                "\u0434\u0430\u0432\u0430\u0439",
                "\u043f\u043e\u0440\u0430\u0431\u043e\u0442\u0430\u0439",
                "\u043f\u043e\u0443\u0447\u0438\u0441\u044c",
                "\u0443\u0447\u0438\u0441\u044c",
                "\u0440\u0430\u0431\u043e\u0442\u0430\u0439",
                "\u043f\u043e\u0438\u0433\u0440\u0430\u0439",
                "\u0441\u0442\u043e\u043f",
                "\u043e\u0441\u0442\u0430\u043d\u043e\u0432",
                "\u043f\u0440\u0435\u043a\u0440\u0430\u0442\u0438",
                "\u043e\u0442\u043c\u0435\u043d\u0438",
                "\u043f\u043e\u043a\u043e\u0440\u043c\u0438",
                "\u043d\u0430\u043a\u043e\u0440\u043c\u0438",
                "\u043d\u0430\u043f\u043e\u0438",
                "\u0434\u0430\u0439 \u043b\u0435\u043a\u0430\u0440",
                "\u0434\u0430\u0439 \u043f\u043e\u0434\u0430\u0440\u043e\u043a",
                "\u043a\u0443\u043f\u0438",
                "\u043a\u0443\u0448\u0430\u0439",
                "\u043f\u043e\u0435\u0448\u044c",
                "start work", "start study", "start play", "buy", "feed", "drink", "use medicine", "stop",
                "\u53BB\u5B66\u4E60", "\u5B66\u4E60", "\u53BB\u5DE5\u4F5C", "\u5DE5\u4F5C", "\u53BB\u73A9", "\u73A9",
                "\u505C\u6B62", "\u53D6\u6D88", "\u4E70", "\u4E70\u6C34", "\u5582\u5979", "\u8BA9\u5979\u559D\u6C34", "\u7ED9\u5979\u5403\u836F", "\u4E70\u793C\u7269");
        }

        private static bool IsPendingSelectionCancelCommand(string normalizedText)
        {
            return ContainsAny(normalizedText,
                "\u0441\u0442\u043e\u043f",
                "\u043e\u0441\u0442\u0430\u043d\u043e\u0432\u0438\u0441\u044c",
                "\u043e\u0441\u0442\u0430\u043d\u043e\u0432\u0438",
                "\u043e\u0442\u043c\u0435\u043d\u0430",
                "\u043e\u0442\u043c\u0435\u043d\u0438",
                "\u043d\u0435 \u043d\u0430\u0434\u043e",
                "\u043d\u0435 \u043d\u0443\u0436\u043d\u043e",
                "\u0445\u0432\u0430\u0442\u0438\u0442",
                "cancel", "stop", "never mind", "\u505C\u6B62", "\u53D6\u6D88", "\u4E0D\u7528\u4E86", "\u7B97\u4E86");
        }

        private static string GetItemCategoryLabel(List<Food> items)
        {
            if (items.All(i => i.Type == Food.FoodType.Drink))
                return "drink";

            if (items.All(i => i.Type == Food.FoodType.Drug || i.Type == Food.FoodType.Functional))
                return "medicine";

            if (items.All(i => i.Type == Food.FoodType.Gift))
                return "gift";

            if (items.All(i => i.Type == Food.FoodType.Food || i.Type == Food.FoodType.Meal || i.Type == Food.FoodType.Snack))
                return "food";

            return "item";
        }

        private static string GetTypeLabel(GraphHelper.Work.WorkType type)
        {
            return type switch
            {
                GraphHelper.Work.WorkType.Study => "study",
                GraphHelper.Work.WorkType.Work => "work",
                GraphHelper.Work.WorkType.Play => "play",
                _ => "activity"
            };
        }

        private static bool ContainsAny(string text, params string[] needles)
        {
            return needles.Any(n => text.Contains(n, StringComparison.Ordinal));
        }

        private static bool IsLikelyQuestion(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return false;

            string trimmed = text.Trim();
            if (trimmed.Contains('?'))
                return true;

            string normalized = NormalizeCommandText(trimmed);
            return normalized.StartsWith("\u0447\u0442\u043e ", StringComparison.Ordinal) ||
                   normalized.StartsWith("\u0447\u0435\u043c ", StringComparison.Ordinal) ||
                   normalized.StartsWith("\u043a\u0430\u043a\u043e\u0439 ", StringComparison.Ordinal) ||
                   normalized.StartsWith("\u043a\u0430\u043a\u0430\u044f ", StringComparison.Ordinal) ||
                   normalized.StartsWith("\u043a\u0430\u043a\u043e\u0435 ", StringComparison.Ordinal) ||
                   normalized.StartsWith("\u043a\u0430\u043a\u0438\u0435 ", StringComparison.Ordinal) ||
                   normalized.StartsWith("\u043f\u043e\u0447\u0435\u043c\u0443 ", StringComparison.Ordinal) ||
                   normalized.StartsWith("\u0437\u0430\u0447\u0435\u043c ", StringComparison.Ordinal) ||
                   normalized.StartsWith("how ", StringComparison.Ordinal) ||
                   normalized.StartsWith("what ", StringComparison.Ordinal) ||
                   normalized.StartsWith("why ", StringComparison.Ordinal);
        }

        private static string NormalizeCommandText(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return string.Empty;

            var chars = text
                .ToLowerInvariant()
                .Select(ch => char.IsLetterOrDigit(ch) || char.IsWhiteSpace(ch) ? ch : ' ')
                .ToArray();
            return string.Join(" ", new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        private static bool TryExtractCommandText(string content, out string commandText)
        {
            commandText = string.Empty;
            if (string.IsNullOrWhiteSpace(content))
                return false;

            string trimmed = content.Trim();
            string[] prefixes = ["/", "!", "cmd ", "command ", "\u043a\u043e\u043c\u0430\u043d\u0434\u0430 ", "\u043f\u0440\u0438\u043a\u0430\u0437 "];
            foreach (string prefix in prefixes)
            {
                if (!trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                commandText = trimmed[prefix.Length..].Trim();
                return !string.IsNullOrWhiteSpace(commandText);
            }

            return false;
        }

        private static object CreateMicIcon()
        {
            var accentBrush = new SolidColorBrush(Color.FromRgb(35, 96, 198));
            var outerArc = new Path
            {
                Stroke = accentBrush,
                StrokeThickness = 2.4,
                Data = Geometry.Parse("M 12.0 1.8 C 19.2 6.5 19.2 15.5 12.0 20.2"),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };

            var middleArc = new Path
            {
                Stroke = accentBrush,
                StrokeThickness = 2.4,
                Data = Geometry.Parse("M 7.8 4.5 C 13.4 8.0 13.4 14.0 7.8 17.5"),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };

            var innerArc = new Path
            {
                Stroke = accentBrush,
                StrokeThickness = 2.4,
                Data = Geometry.Parse("M 3.4 7.3 C 6.6 9.4 6.6 12.6 3.4 14.7"),
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };

            var canvas = new Canvas
            {
                Width = 22,
                Height = 22
            };

            canvas.Children.Add(outerArc);
            canvas.Children.Add(middleArc);
            canvas.Children.Add(innerArc);
            return canvas;
        }

        private static object CreateBusyIcon()
        {
            return new TextBlock
            {
                Text = "...",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(55, 111, 211)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private static ControlTemplate CreateRoundButtonTemplate()
        {
            return (ControlTemplate)XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>" +
                "<Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='26' SnapsToDevicePixels='True'>" +
                "<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "</Border>" +
                "</ControlTemplate>");
        }

        internal static void SendWinH()
        {
            INPUT[] inputs =
            {
                CreateKeyboardInput(VK_LWIN, false),
                CreateKeyboardInput((ushort)'H', false),
                CreateKeyboardInput((ushort)'H', true),
                CreateKeyboardInput(VK_LWIN, true),
            };

            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
            if (sent != inputs.Length)
            {
                int error = Marshal.GetLastWin32Error();
                SendWinHWithKeybdEvent();
                if (error != 0)
                    SmartLolisLog.Info($"SendInput fallback used. Win32 error: {error}");
            }
        }

        private static void SendWinHWithKeybdEvent()
        {
            keybd_event(VK_LWIN, 0, 0, 0);
            keybd_event((byte)'H', 0, 0, 0);
            keybd_event((byte)'H', 0, KEYEVENTF_KEYUP_BYTE, 0);
            keybd_event(VK_LWIN, 0, KEYEVENTF_KEYUP_BYTE, 0);
        }

        private static INPUT CreateKeyboardInput(ushort key, bool keyUp)
        {
            return new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new INPUTUNION
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = key,
                        wScan = 0,
                        dwFlags = keyUp ? KEYEVENTF_KEYUP : 0,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
        }

        private const int INPUT_KEYBOARD = 1;
        private const uint KEYEVENTF_KEYUP = 0x0002;
        private const byte KEYEVENTF_KEYUP_BYTE = 0x02;
        private const byte VK_LWIN = 0x5B;
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, int dwExtraInfo);

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public int type;
            public INPUTUNION U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)]
            public KEYBDINPUT ki;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private sealed class PendingActivitySelection
        {
            public PendingActivitySelection(GraphHelper.Work.WorkType type, List<GraphHelper.Work> options)
            {
                Type = type;
                Options = options;
            }

            public GraphHelper.Work.WorkType Type { get; }
            public List<GraphHelper.Work> Options { get; }
        }

        private sealed class PendingItemSelection
        {
            public PendingItemSelection(string categoryLabel, List<Food> options)
            {
                CategoryLabel = categoryLabel;
                Options = options;
            }

            public string CategoryLabel { get; }
            public List<Food> Options { get; }
        }

    }
}
