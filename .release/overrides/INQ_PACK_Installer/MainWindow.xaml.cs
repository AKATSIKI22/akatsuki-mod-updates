using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using INQ_PACK_Installer.Models;
using INQ_PACK_Installer.Pages;
using INQ_PACK_Installer.Services;

namespace INQ_PACK_Installer;

public partial class MainWindow : Window, IComponentConnector
{
	private sealed class Snowflake(FrameworkElement element)
	{
		public FrameworkElement Element { get; } = element;

		public double X { get; set; }

		public double Y { get; set; }

		public double FallSpeed { get; set; }

		public double Breeze { get; set; }

		public double SwayWidth { get; set; }

		public double SwaySpeed { get; set; }

		public double Phase { get; set; }

		public double MaxOpacity { get; set; }

		public RotateTransform? Rotation { get; set; }

		public double InitialRotation { get; set; }

		public double RotationSpeed { get; set; }
	}

	private sealed class FrameParticle
	{
		public Rectangle Element { get; }

		public double X { get; set; }

		public double Y { get; set; }

		public double VelocityX { get; set; }

		public double VelocityY { get; set; }

		public double Age { get; set; }

		public double Lifetime { get; set; }

		public double MaxOpacity { get; set; }

		public FrameParticle(Rectangle element)
		{
			Element = element;
		}
	}

	private readonly List<Page> _pages = new List<Page>();

	private int _currentPage;

	private bool _componentsSelectionPrepared;

	private bool _languageSelectorReady;

	private readonly DispatcherTimer _frameParticleTimer;

	private readonly DispatcherTimer _draftSaveTimer;

	private bool _draftSaveSuspended;

	private bool _installationSucceeded;

	private readonly Stopwatch _frameParticleClock = new Stopwatch();

	private readonly Random _frameParticleRandom = new Random();

	private readonly List<FrameParticle> _frameParticles = new List<FrameParticle>();

	private readonly List<Snowflake> _snowflakes = new List<Snowflake>();

	private double _frameParticleLastFrame;

	private double _frameParticleSpawnBudget;

	private Border[] _stepDots;

	private TextBlock[] _stepNumbers;

	private TextBlock[] _stepLabels;

	private static readonly SolidColorBrush _dotActive = new SolidColorBrush(Color.FromRgb(201, 30, 62));

	private static readonly SolidColorBrush _dotDone = new SolidColorBrush(Color.FromRgb(34, 197, 94));

	private static readonly SolidColorBrush _dotInactive = new SolidColorBrush(Color.FromRgb(42, 42, 48));

	private static readonly SolidColorBrush _labelActive = new SolidColorBrush(Color.FromRgb(201, 30, 62));

	private static readonly SolidColorBrush _labelDone = new SolidColorBrush(Color.FromRgb(34, 197, 94));

	private static readonly SolidColorBrush _labelNormal = new SolidColorBrush(Color.FromRgb(204, 204, 204));

	private static readonly SolidColorBrush _labelDim = new SolidColorBrush(Color.FromRgb(85, 85, 85));

	private static readonly SolidColorBrush _bgActive = new SolidColorBrush(Color.FromRgb(35, 12, 19));

	private static readonly SolidColorBrush _bgInactive = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));

	public List<WotClient> WotClients { get; private set; } = new List<WotClient>();

	public WotClient? SelectedClient { get; set; }

	public List<ModComponent> Components { get; } = ComponentsConfig.Build();

	public HashSet<string> SelectedComponentIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public HashSet<string> SelectedPmodFunctionIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public ObservableCollection<PmodFunctionOption> PmodFunctions { get; } = new ObservableCollection<PmodFunctionOption>
	{
		new PmodFunctionOption
		{
			Id = "zoomX",
			Name = "Кратність снайперського прицілу: ×1, ×2, ×4, ×8, ×16, ×25, ×32"
		},
		new PmodFunctionOption
		{
			Id = "noDynamic",
			Name = "Вимкнути похитування прицілу та/або камери"
		},
		new PmodFunctionOption
		{
			Id = "noBinoculars",
			Name = "Вимкнути затемнення у снайперському режимі"
		},
		new PmodFunctionOption
		{
			Id = "loginWindow",
			Name = "Зберігати вибраний сервер у вікні входу в гру"
		},
		new PmodFunctionOption
		{
			Id = "noFlashBang",
			Name = "Вимкнути червоні спалахи при попаданні по вашому танку"
		},
		new PmodFunctionOption
		{
			Id = "noShockWave",
			Name = "Вимкнути тряску камери при попаданні по вашому танку"
		},
		new PmodFunctionOption
		{
			Id = "horizontalStabilizer",
			Name = "Змінити поведінку горизонтальної стабілізації"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\exhaustSmoke",
			Name = "Tweaker: вимкнення диму із вихлопної труби"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\deadTankSmoke",
			Name = "Tweaker: вимкнення диму зі знищених танків"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\shellExplosion",
			Name = "Tweaker: вимкнення диму й полум'я під час пострілу"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\armorHit",
			Name = "Tweaker: вимкнення ефектів влучень у танк"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\tankDestruction",
			Name = "Tweaker: вимкнення ефектів знищення танка"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\objectHit",
			Name = "Tweaker: вимкнення ефектів вибухів снарядів"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\clouds",
			Name = "Tweaker: вимкнення хмар"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\reducedGraphics",
			Name = "Tweaker: знижені налаштування графіки (стиснуті текстури графіки)"
		},
		new PmodFunctionOption
		{
			Id = "MAIN\\gfx\\tweaker\\skyFog",
			Name = "Tweaker: вимкнення туману неба"
		}
	};

	public bool CleanMods { get; set; } = false;

	public bool CleanCache { get; set; } = false;

	public bool DeleteReplays { get; set; }

	public bool DeleteUpdates { get; set; }

	public bool DeleteOldModVersions { get; set; }

	public bool ResetSettings { get; set; }

	public bool ShowPreview { get; set; } = true;

	public bool RememberSelectedMods { get => true; set { } }

	public string SelectedPresetName { get; set; } = AkatsukiAdditions.SelectionName;

	public string ExtractedDir => ResourceExtractor.Dir;

	private static bool ContainsCyrillic(string value)
	{
		foreach (char c in value)
		{
			if ((c >= 'Ѐ' && c <= 'ӿ') || (c >= 'Ԁ' && c <= 'ԯ'))
			{
				return true;
			}
		}
		return false;
	}

	private static bool IsProcessRunning(params string[] names)
	{
		try
		{
			HashSet<string> running = (from p in Process.GetProcesses()
				select p.ProcessName).ToHashSet(StringComparer.OrdinalIgnoreCase);
			return names.Any((string n) => running.Contains(System.IO.Path.GetFileNameWithoutExtension(n)));
		}
		catch
		{
			return false;
		}
	}

	private bool ValidateBeforeComponents()
	{
		if (SelectedClient == null)
		{
			MessageBox.Show(LanguageService.T("Оберіть папку з грою!", "Select the game folder!"), LanguageService.T("Помилка", "Error"), MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return false;
		}
		if (IsProcessRunning("WorldOfTanks.exe"))
		{
			if (!ProcessWarningDialog.Ask(this))
			{
				return false;
			}
			string[] array = new string[1] { "WorldOfTanks" };
			foreach (string processName in array)
			{
				try
				{
					Process[] processesByName = Process.GetProcessesByName(processName);
					for (int j = 0; j < processesByName.Length; j++)
					{
						processesByName[j].Kill(entireProcessTree: true);
					}
				}
				catch
				{
				}
			}
		}
		if (ContainsCyrillic(SelectedClient.Path))
		{
			MessageBox.Show(LanguageService.T("У шляху до гри є кирилиця. Для модів WoT це може ламати встановлення. Перенеси гру в шлях без кирилиці.", "The game path contains Cyrillic characters. WoT mods may break with such paths. Move the game to a path without Cyrillic characters."), "AKATSUKI MOD", MessageBoxButton.OK, MessageBoxImage.Exclamation);
			return false;
		}
		return true;
	}

	public MainWindow()
	{
		InitializeComponent();
		WinterSnowman.Visibility = ((!SeasonalTheme.WinterEnabled) ? Visibility.Collapsed : Visibility.Visible);
		WinterTrim.Visibility = ((!SeasonalTheme.WinterEnabled) ? Visibility.Collapsed : Visibility.Visible);
		_frameParticleTimer = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromMilliseconds(33.0)
		};
		_frameParticleTimer.Tick += FrameParticleTimer_Tick;
		_draftSaveTimer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(250.0)
		};
		_draftSaveTimer.Tick += (object? _, EventArgs _) =>
		{
			_draftSaveTimer.Stop();
			SaveDraftNow();
		};
		Loaded += MainWindow_Loaded;
		Closed += MainWindow_Closed;
		_stepDots = new Border[6] { Step1Dot, Step2Dot, Step3Dot, Step4Dot, Step5Dot, Step6Dot };
		_stepNumbers = new TextBlock[6] { Step1Number, Step2Number, Step3Number, Step4Number, Step5Number, Step6Number };
		_stepLabels = new TextBlock[6] { Step1Label, Step2Label, Step3Label, Step4Label, Step5Label, Step6Label };
		LanguageSelector.SelectedIndex = LanguageService.IsRussian ? 2 : (LanguageService.IsEnglish ? 1 : 0);
		_languageSelectorReady = true;
		ApplyLanguage();
		LoadingPanel.Visibility = Visibility.Collapsed;
	}

	private void MainWindow_Loaded(object sender, RoutedEventArgs e)
	{
		if (_frameParticleTimer.IsEnabled)
		{
			return;
		}
		_frameParticleClock.Restart();
		_frameParticleLastFrame = 0.0;
		_frameParticleSpawnBudget = 0.0;
		for (int i = 0; i < 10; i++)
		{
			SpawnFrameParticle(startAtRandomAge: true);
		}
		if (SeasonalTheme.WinterEnabled)
		{
			for (int j = 0; j < 48; j++)
			{
				SpawnSnowflake(fillViewport: true);
			}
		}
		_frameParticleTimer.Start();
	}

	private void MainWindow_Closed(object? sender, EventArgs e)
	{
		_draftSaveTimer.Stop();
		SaveDraftNow();
		_frameParticleTimer.Stop();
		_frameParticleClock.Stop();
		FrameParticleCanvas.Children.Clear();
		_frameParticles.Clear();
		SnowfallCanvas.Children.Clear();
		_snowflakes.Clear();
	}

	private void FrameParticleTimer_Tick(object? sender, EventArgs e)
	{
		if (!IsVisible || WindowState == WindowState.Minimized)
		{
			return;
		}
		double totalSeconds = _frameParticleClock.Elapsed.TotalSeconds;
		double num = Math.Clamp(totalSeconds - _frameParticleLastFrame, 0.0, 0.08);
		_frameParticleLastFrame = totalSeconds;
		_frameParticleSpawnBudget += num * 5.5;
		while (_frameParticleSpawnBudget >= 1.0 && _frameParticles.Count < 18)
		{
			SpawnFrameParticle(startAtRandomAge: false);
			_frameParticleSpawnBudget--;
		}
		for (int num2 = _frameParticles.Count - 1; num2 >= 0; num2--)
		{
			FrameParticle frameParticle = _frameParticles[num2];
			frameParticle.Age += num;
			if (frameParticle.Age >= frameParticle.Lifetime)
			{
				FrameParticleCanvas.Children.Remove(frameParticle.Element);
				_frameParticles.RemoveAt(num2);
			}
			else
			{
				frameParticle.X += frameParticle.VelocityX * num;
				frameParticle.Y += frameParticle.VelocityY * num;
				double num3 = Math.Clamp(frameParticle.Age / frameParticle.Lifetime, 0.0, 1.0);
				double val = Math.Clamp(num3 / 0.14, 0.0, 1.0);
				double val2 = Math.Clamp((1.0 - num3) / 0.42, 0.0, 1.0);
				frameParticle.Element.Opacity = Math.Min(val, val2) * frameParticle.MaxOpacity;
				Canvas.SetLeft(frameParticle.Element, frameParticle.X - frameParticle.Element.Width / 2.0);
				Canvas.SetTop(frameParticle.Element, frameParticle.Y - frameParticle.Element.Height / 2.0);
			}
		}
		if (!SeasonalTheme.WinterEnabled)
		{
			return;
		}
		double actualWidth = SnowfallCanvas.ActualWidth;
		double actualHeight = SnowfallCanvas.ActualHeight;
		if (actualWidth < 50.0 || actualHeight < 50.0)
		{
			return;
		}
		if (_snowflakes.Count == 0)
		{
			for (int i = 0; i < 48; i++)
			{
				SpawnSnowflake(fillViewport: true);
			}
		}
		foreach (Snowflake snowflake in _snowflakes)
		{
			snowflake.Y += snowflake.FallSpeed * num;
			snowflake.X += snowflake.Breeze * num;
			if (snowflake.Y > actualHeight + 7.0)
			{
				snowflake.Y = -7.0 - _frameParticleRandom.NextDouble() * 60.0;
			}
			if (snowflake.X < -35.0)
			{
				snowflake.X = actualWidth + 20.0;
			}
			if (snowflake.X > actualWidth + 35.0)
			{
				snowflake.X = -20.0;
			}
			double num4 = Math.Sin(totalSeconds * snowflake.SwaySpeed + snowflake.Phase) * snowflake.SwayWidth;
			Canvas.SetLeft(snowflake.Element, snowflake.X + num4);
			Canvas.SetTop(snowflake.Element, snowflake.Y);
			snowflake.Element.Opacity = snowflake.MaxOpacity * (0.84 + 0.16 * Math.Sin(totalSeconds * 1.3 + snowflake.Phase));
			if (snowflake.Rotation != null)
			{
				snowflake.Rotation.Angle = snowflake.InitialRotation + totalSeconds * snowflake.RotationSpeed;
			}
		}
	}

	private void SpawnSnowflake(bool fillViewport)
	{
		double actualWidth = SnowfallCanvas.ActualWidth;
		double actualHeight = SnowfallCanvas.ActualHeight;
		if (!(actualWidth < 50.0) && !(actualHeight < 50.0))
		{
			double num = _frameParticleRandom.NextDouble();
			bool flag = _frameParticleRandom.NextDouble() < 0.42;
			double num2 = (flag ? (8.0 + num * 5.0) : (1.5 + num * 2.8));
			bool flag2 = _frameParticleRandom.NextDouble() < (flag ? 0.78 : 0.6);
			int num3 = (flag ? 95 : 180);
			double x;
			if (flag2)
			{
				x = ((_frameParticleRandom.Next(2) == 0) ? (12.0 + _frameParticleRandom.NextDouble() * Math.Min(num3, actualWidth * 0.2)) : (actualWidth - 12.0 - _frameParticleRandom.NextDouble() * Math.Min(num3, actualWidth * 0.2)));
			}
			else
			{
				x = _frameParticleRandom.NextDouble() * actualWidth;
			}
			RotateTransform rotateTransform = null;
			FrameworkElement frameworkElement;
			if (flag)
			{
				rotateTransform = new RotateTransform();
				frameworkElement = new System.Windows.Shapes.Path
				{
					Width = num2,
					Height = num2,
					Data = Geometry.Parse("M 10,1 L 10,19 M 2.2,5.5 L 17.8,14.5 M 2.2,14.5 L 17.8,5.5 M 7.3,4 L 10,5.6 L 12.7,4 M 7.3,16 L 10,14.4 L 12.7,16 M 3.7,8 L 6,7.6 L 5.5,5 M 16.3,12 L 14,12.4 L 14.5,15 M 3.7,12 L 6,12.4 L 5.5,15 M 16.3,8 L 14,7.6 L 14.5,5"),
					Stroke = new SolidColorBrush(Color.FromRgb(227, 243, 248)),
					StrokeThickness = 1.2,
					StrokeStartLineCap = PenLineCap.Round,
					StrokeEndLineCap = PenLineCap.Round,
					Stretch = Stretch.Fill,
					RenderTransformOrigin = new Point(0.5, 0.5),
					RenderTransform = rotateTransform,
					IsHitTestVisible = false
				};
			}
			else
			{
				frameworkElement = new Ellipse
				{
					Width = num2,
					Height = num2,
					Fill = new SolidColorBrush(Color.FromRgb(231, 243, 248)),
					IsHitTestVisible = false
				};
			}
			Snowflake snowflake = new Snowflake(frameworkElement)
			{
				X = x,
				Y = (fillViewport ? (_frameParticleRandom.NextDouble() * actualHeight) : (0.0 - num2)),
				FallSpeed = 16.0 + num * (double)(flag ? 30 : 47),
				Breeze = -4.0 + _frameParticleRandom.NextDouble() * 10.0,
				SwayWidth = 8.0 + _frameParticleRandom.NextDouble() * 20.0,
				SwaySpeed = 0.4 + _frameParticleRandom.NextDouble() * 0.8,
				Phase = _frameParticleRandom.NextDouble() * Math.PI * 2.0,
				MaxOpacity = (flag ? (0.32 + num * 0.3) : (0.18 + num * 0.32)),
				Rotation = rotateTransform,
				InitialRotation = _frameParticleRandom.NextDouble() * 60.0,
				RotationSpeed = -12.0 + _frameParticleRandom.NextDouble() * 24.0
			};
			Canvas.SetLeft(frameworkElement, snowflake.X);
			Canvas.SetTop(frameworkElement, snowflake.Y);
			frameworkElement.Opacity = snowflake.MaxOpacity;
			_snowflakes.Add(snowflake);
			SnowfallCanvas.Children.Add(frameworkElement);
		}
	}

	private void SpawnFrameParticle(bool startAtRandomAge)
	{
		double actualWidth = FrameParticleCanvas.ActualWidth;
		double actualHeight = FrameParticleCanvas.ActualHeight;
		if (!(actualWidth < 50.0) && !(actualHeight < 50.0))
		{
			double num = 10.0 + _frameParticleRandom.NextDouble() * 20.0;
			double num2 = (_frameParticleRandom.NextDouble() - 0.5) * 10.0;
			double x;
			double y;
			double num3;
			double num4;
			switch (_frameParticleRandom.Next(4))
			{
			case 0:
				x = 12.0 + _frameParticleRandom.NextDouble() * (actualWidth - 24.0);
				y = 1.0;
				num3 = num2;
				num4 = num;
				break;
			case 1:
				x = actualWidth - 1.0;
				y = 12.0 + _frameParticleRandom.NextDouble() * (actualHeight - 24.0);
				num3 = 0.0 - num;
				num4 = num2;
				break;
			case 2:
				x = 12.0 + _frameParticleRandom.NextDouble() * (actualWidth - 24.0);
				y = actualHeight - 1.0;
				num3 = num2;
				num4 = 0.0 - num;
				break;
			default:
				x = 1.0;
				y = 12.0 + _frameParticleRandom.NextDouble() * (actualHeight - 24.0);
				num3 = num;
				num4 = num2;
				break;
			}
			Rectangle rectangle = new Rectangle
			{
				Width = 1.3 + _frameParticleRandom.NextDouble() * 1.1,
				Height = 5.0 + _frameParticleRandom.NextDouble() * 7.0,
				RadiusX = 0.6,
				RadiusY = 0.6,
				Fill = new SolidColorBrush((_frameParticleRandom.NextDouble() < 0.7) ? Color.FromRgb(201, 30, 62) : Color.FromRgb(235, 65, 95)),
				RenderTransformOrigin = new Point(0.5, 0.5),
				RenderTransform = new RotateTransform(Math.Atan2(num4, num3) * 180.0 / Math.PI - 90.0),
				IsHitTestVisible = false
			};
			FrameParticle frameParticle = new FrameParticle(rectangle)
			{
				X = x,
				Y = y,
				VelocityX = num3,
				VelocityY = num4,
				Lifetime = 1.0 + _frameParticleRandom.NextDouble() * 0.8,
				MaxOpacity = 0.23 + _frameParticleRandom.NextDouble() * 0.34
			};
			frameParticle.Age = (startAtRandomAge ? (_frameParticleRandom.NextDouble() * frameParticle.Lifetime * 0.75) : 0.0);
			frameParticle.X += frameParticle.VelocityX * frameParticle.Age;
			frameParticle.Y += frameParticle.VelocityY * frameParticle.Age;
			Canvas.SetLeft(rectangle, frameParticle.X - rectangle.Width / 2.0);
			Canvas.SetTop(rectangle, frameParticle.Y - rectangle.Height / 2.0);
			_frameParticles.Add(frameParticle);
			FrameParticleCanvas.Children.Add(rectangle);
		}
	}

	private void ApplyLanguage()
	{
		WindowSubtitleText.Text = LanguageService.T("World of Tanks Modpack Installer", "World of Tanks Modpack Installer");
		LanguageSelector.ToolTip = LanguageService.T("Мова інсталятора", "Installer language");
		BtnMinimize.ToolTip = LanguageService.T("Згорнути", "Minimize");
		BtnWindowClose.ToolTip = LanguageService.T("Закрити", "Close");
		BtnCancel.Content = LanguageService.T("Скасувати", "Cancel");

		BtnBack.Content = LanguageService.T("← Назад", "← Back");
		BtnNext.Content = LanguageService.T("Далі →", "Next →");
		LoadStatus.Text = LanguageService.T("Підготовка до встановлення", "Preparing for installation");
		Step1Label.Text = LanguageService.T("Ліцензія", "License");
		Step2Label.Text = LanguageService.T("Папка гри", "Game folder");
		Step3Label.Text = LanguageService.T("Компоненти", "Components");
		Step4Label.Text = LanguageService.T("Важкі графічні моди", "Heavy graphics mods");
		Step5Label.Text = "PMOD / Tweaker";
		Step6Label.Text = LanguageService.T("Підтвердження", "Confirmation");
	}

	private void LanguageSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_languageSelectorReady && LanguageSelector.SelectedItem is ComboBoxItem { Tag: var tag })
		{
			LanguageService.SetLanguage(string.Equals(tag?.ToString(), "ru", StringComparison.OrdinalIgnoreCase) ? AppLanguage.Russian : string.Equals(tag?.ToString(), "en", StringComparison.OrdinalIgnoreCase) ? AppLanguage.English : AppLanguage.Ukrainian);
			RefreshLanguage();
		}
	}

	private void RefreshLanguage()
	{
		ApplyLanguage();
		foreach (ModComponent component in Components)
		{
			component.RefreshLanguage();
		}
		foreach (PmodFunctionOption pmodFunction in PmodFunctions)
		{
			pmodFunction.RefreshLanguage();
		}
		foreach (Page page in _pages)
		{
			if (!(page is WelcomePage welcomePage))
			{
				if (!(page is SelectDirPage selectDirPage))
				{
					if (!(page is SelectComponentsPage selectComponentsPage))
					{
						if (!(page is PmodFunctionsPage pmodFunctionsPage))
						{
							if (!(page is ConfirmPage confirmPage))
							{
								if (page is InstallingPage installingPage)
								{
									installingPage.RefreshLanguage();
								}
							}
							else
							{
								confirmPage.RefreshLanguage();
							}
						}
						else
						{
							pmodFunctionsPage.RefreshLanguage();
						}
					}
					else
					{
						selectComponentsPage.RefreshLanguage();
					}
				}
				else
				{
					selectDirPage.RefreshLanguage();
				}
			}
			else
			{
				welcomePage.RefreshLanguage();
			}
		}
	}

	public async Task PrepareAsync()
	{
		Progress<(int pct, string msg)> progress = new Progress<(int, string)>(((int pct, string msg) p) =>
		{
			LoadProgress.Value = p.pct;
			LoadStatus.Text = p.msg;
		});
		await Task.Run(() => ResourceExtractor.ExtractUiAssets(progress));
		WotClients = AkatsukiPreview.Enabled ? AkatsukiPreview.Clients() : await Task.Run((Func<List<WotClient>>)WotFinder.FindClients);
		if (WotClients.Any())
		{
			SelectedClient = WotClients.First();
		}
		if (SelectedClient != null)
		{
			InstallerDraft installerDraft = InstallerDraftService.Load(SelectedClient);
			if (installerDraft != null)
			{
				ApplyDraftOptions(installerDraft);
			}
		}
		_pages.Add(new WelcomePage(this));
		_pages.Add(new SelectDirPage(this));
		_pages.Add(new SelectComponentsPage(this));
		_pages.Add(new SelectComponentsPage(this, heavyGraphicsOnly: true));
		_pages.Add(new PmodFunctionsPage(this));
		_pages.Add(new ConfirmPage(this));
		_pages.Add(new InstallingPage(this));
		foreach (ModComponent item in Components.SelectMany(Flatten))
		{
			item.PropertyChanged += (object? _, PropertyChangedEventArgs e) =>
			{
				if (e.PropertyName == "IsSelected")
				{
					ScheduleDraftSave();
				}
			};
		}
		foreach (PmodFunctionOption pmodFunction in PmodFunctions)
		{
			pmodFunction.PropertyChanged += (object? _, PropertyChangedEventArgs e) =>
			{
				if (!(e.PropertyName == "IsSelected") && !(e.PropertyName == "IsCustomZoom"))
				{
					string? propertyName = e.PropertyName;
					if (propertyName == null || !propertyName.StartsWith("ZoomStep", StringComparison.Ordinal))
					{
						return;
					}
				}
				ScheduleDraftSave();
			};
		}
		LoadingPanel.Visibility = Visibility.Collapsed;
		GoTo(0);
        if (!AkatsukiPreview.Enabled) _ = ProbeModSourcesAsync();
	}

    public void PreparePreviewSelection()
    {
        PrepareRememberedSelection();
        GoTo(2);
    }

    public async Task ExportPreviewImages(string path)
    {
        void Save(string destination)
        {
            UpdateLayout();
            var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(this);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
            using var output = File.Create(destination); encoder.Save(output);
        }
        GoTo(0);
        await Task.Delay(300);
        PageFrame.BeginAnimation(OpacityProperty, null); PageFrame.Opacity = 1;
        Save(path);
        GoTo(2);
        await Task.Delay(300);
        PageFrame.BeginAnimation(OpacityProperty, null); PageFrame.Opacity = 1;
        Save(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, "AKATSUKI_MOD_Components.png"));
    }

	public void ShowCompletionPreview()
	{
		_pages.Clear();
		InstallingPage installingPage = new InstallingPage(this);
		_pages.Add(installingPage);
		LoadingPanel.Visibility = Visibility.Collapsed;
		GoTo(0);
		installingPage.ShowCompletionPreview();
	}

	public void ShowDownloadPreview()
	{
		_pages.Clear();
		InstallingPage installingPage = new InstallingPage(this);
		_pages.Add(installingPage);
		LoadingPanel.Visibility = Visibility.Collapsed;
		GoTo(0);
		installingPage.ShowDownloadPreview();
	}

	public void LoadBanner(string filename)
	{
	}

	public void GoTo(int index)
	{
		_currentPage = index;
		bool flag = index == _pages.Count - 1;
		PageFrame.Navigate(_pages[index]);
		AnimatePageArrival();
		if (_pages[index] is ConfirmPage confirmPage)
		{
			confirmPage.Refresh();
		}
		UpdateStepNavigation(index, flag);
		BtnBack.IsEnabled = index > 0 && !flag;
		BtnBack.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		BtnCancel.IsEnabled = !flag;
		BtnCancel.Visibility = (flag ? Visibility.Collapsed : Visibility.Visible);
		BtnNext.Content = (flag ? LanguageService.T("Закрити", "Close") : LanguageService.T("Далі →", "Next →"));
		BtnNext.IsEnabled = !(_pages[index] is WelcomePage welcomePage) || welcomePage.CanContinue;
		LanguageSelector.IsEnabled = !flag;
        if (AkatsukiPreview.Enabled && index >= 5) BtnNext.IsEnabled = false;
	}

	private void AnimatePageArrival()
	{
		Transform renderTransform = PageFrame.RenderTransform;
		TranslateTransform offset = renderTransform as TranslateTransform;
		if (offset == null || offset.IsFrozen)
		{
			offset = new TranslateTransform();
			PageFrame.RenderTransform = offset;
		}
		PageFrame.BeginAnimation(UIElement.OpacityProperty, null);
		offset.BeginAnimation(TranslateTransform.YProperty, null);
		PageFrame.Opacity = 0.0;
		offset.Y = 8.0;
		Dispatcher.BeginInvoke((Action)(() =>
		{
			Duration duration = new Duration(TimeSpan.FromMilliseconds(190.0));
			CubicEase easingFunction = new CubicEase
			{
				EasingMode = EasingMode.EaseOut
			};
			PageFrame.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1.0, duration)
			{
				EasingFunction = easingFunction
			});
			offset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, duration)
			{
				EasingFunction = easingFunction
			});
		}), DispatcherPriority.Render);
	}

	private void UpdateStepNavigation(int index, bool isLast)
	{
		StepNavigation.Visibility = (isLast ? Visibility.Collapsed : Visibility.Visible);
		if (!isLast)
		{
			double toValue = Math.Clamp((double)(index + 1) * 100.0 / (double)_stepDots.Length, 0.0, 100.0);
			StepProgressBar.BeginAnimation(RangeBase.ValueProperty, new DoubleAnimation(toValue, TimeSpan.FromMilliseconds(260.0))
			{
				EasingFunction = new CubicEase
				{
					EasingMode = EasingMode.EaseOut
				}
			});
			for (int i = 0; i < _stepDots.Length; i++)
			{
				bool flag = i == index;
				bool flag2 = i < index;
				_stepLabels[i].Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
				Border obj = _stepDots[i];
				Brush background;
				if (flag)
				{
					background = _dotActive;
				}
				else
				{
					background = (flag2 ? _bgActive : Brushes.Transparent);
				}
				obj.Background = background;
				_stepDots[i].BorderBrush = ((flag | flag2) ? _dotActive : _dotInactive);
				TextBlock obj2 = _stepNumbers[i];
				Brush foreground;
				if (flag)
				{
					foreground = Brushes.White;
				}
				else
				{
					foreground = (flag2 ? _dotActive : new SolidColorBrush(Color.FromRgb(122, 130, 141)));
				}
				obj2.Foreground = foreground;
			}
		}
	}

	public void SetNextEnabled(bool enabled)
	{
		if (_currentPage >= 0 && _currentPage < _pages.Count && !(_pages[_currentPage] is InstallingPage))
		{
			BtnNext.IsEnabled = enabled;
		}
	}

	private void BtnBack_Click(object s, RoutedEventArgs e)
	{
		if (_currentPage > 0)
		{
			GoTo(_currentPage - 1);
		}
	}

	private void BtnNext_Click(object s, RoutedEventArgs e)
	{
		if (_currentPage >= _pages.Count - 1)
		{
			Application.Current.Shutdown();
			return;
		}
		if (_pages[_currentPage] is SelectDirPage selectDirPage)
		{
			selectDirPage.SaveOptions();
			if (!ValidateBeforeComponents())
			{
				return;
			}
			PrepareRememberedSelection();
		}
		if (_pages[_currentPage] is SelectComponentsPage)
		{
			SelectedComponentIds.Clear();
			foreach (ModComponent item in from c in Components.SelectMany(Flatten)
				where c.IsSelected && c.IsInstallableSelection && !c.IsHidden
				select c)
			{
				SelectedComponentIds.Add(item.Id);
			}
		}
		if (_pages[_currentPage] is PmodFunctionsPage)
		{
			PmodFunctionOption pmodFunctionOption = PmodFunctions.First((PmodFunctionOption option) => option.IsZoomX);
			if (pmodFunctionOption.IsSelected && pmodFunctionOption.IsCustomZoom && !pmodFunctionOption.TryGetCustomZoomSteps(out double[] _, out string error))
			{
				MessageBox.Show(this, error, LanguageService.T("Некоректні кроки зуму", "Invalid zoom levels"), MessageBoxButton.OK, MessageBoxImage.Exclamation);
				return;
			}
			SelectedPmodFunctionIds.Clear();
			foreach (PmodFunctionOption item2 in PmodFunctions.Where((PmodFunctionOption option) => option.IsSelected))
			{
				SelectedPmodFunctionIds.Add(item2.Id);
			}
		}
		GoTo(_currentPage + 1);
		if (_currentPage == _pages.Count - 1)
		{
			((InstallingPage)_pages[_currentPage]).StartInstall();
		}
	}

	private void PrepareRememberedSelection()
	{
		if (_componentsSelectionPrepared)
		{
			return;
		}
		_componentsSelectionPrepared = true;
		_draftSaveSuspended = true;
		SelectComponentsPage selectComponentsPage = _pages.OfType<SelectComponentsPage>().FirstOrDefault();
		selectComponentsPage?.BeginSelectionUpdate();
		InstallerDraft installerDraft = null;
		try
		{
			if (SelectedClient != null)
			{
				if (RememberSelectedMods)
				{
					InstallerMemoryService.RestoreInstalledComponents(SelectedClient, Components);
				}
				InstallerMemoryService.RestoreInstalledPmodFunctions(SelectedClient, PmodFunctions, RememberSelectedMods);
				installerDraft = InstallerDraftService.Load(SelectedClient);
				if (installerDraft != null && installerDraft.HasSelection)
				{
					string[] array = installerDraft.SelectedComponentIds.Concat(installerDraft.SelectedPmodFunctionIds).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
					PresetService.ApplyPreset(Components, PmodFunctions, new ModPreset
					{
						SelectedIds = array,
						ClearAll = (array.Length == 0)
					});
					PmodFunctionOption pmodFunctionOption = PmodFunctions.FirstOrDefault((PmodFunctionOption option) => option.IsZoomX);
					if (pmodFunctionOption != null && installerDraft.ZoomStepInputs.Count == 7)
					{
						pmodFunctionOption.RestoreZoomStepInputs(installerDraft.ZoomStepInputs);
						pmodFunctionOption.IsCustomZoom = installerDraft.ZoomCustomEnabled;
					}
					SelectedPresetName = installerDraft.PresetName;
					SelectedPmodFunctionIds.Clear();
					foreach (PmodFunctionOption item in PmodFunctions.Where((PmodFunctionOption option) => option.IsSelected))
					{
						SelectedPmodFunctionIds.Add(item.Id);
					}
				}
			}
		}
		finally
		{
			selectComponentsPage?.EndSelectionUpdate();
			_draftSaveSuspended = false;
		}
		if (installerDraft != null && installerDraft.HasSelection)
		{
			selectComponentsPage?.ShowRestoredPresetSelection(SelectedPresetName);
		}
		else if (RememberSelectedMods && Components.SelectMany(Flatten).Any((ModComponent c) => c.IsSelected && !c.HasChildren))
		{
			SelectedPresetName = LanguageService.T("Без пресета", "No preset");
			selectComponentsPage?.ShowNoPresetSelection();
		}
        if ((installerDraft == null || !installerDraft.HasSelection) && (SelectedClient == null || !File.Exists(InstallerMemoryService.GetStateFile(SelectedClient))))
        {
            selectComponentsPage?.BeginSelectionUpdate();
            try { PresetService.ApplyPreset(Components, PmodFunctions, new ModPreset { SelectedIds = AkatsukiAdditions.InitialIds }); }
            finally { selectComponentsPage?.EndSelectionUpdate(); }
            SelectedPresetName = AkatsukiAdditions.SelectionName;
            selectComponentsPage?.ShowRestoredPresetSelection(SelectedPresetName);
        }
		SaveDraftNow();
	}

	private void ApplyDraftOptions(InstallerDraft draft)
	{
		CleanMods = draft.CleanMods;
		CleanCache = draft.CleanCache;
		DeleteReplays = draft.DeleteReplays;
		DeleteUpdates = draft.DeleteUpdates;
		DeleteOldModVersions = draft.DeleteOldModVersions;
		ResetSettings = draft.ResetSettings;
		RememberSelectedMods = draft.RememberSelectedMods;
	}

	public void RestoreDraftOptions(WotClient client)
	{
		InstallerDraft installerDraft = InstallerDraftService.Load(client);
		if (installerDraft != null)
		{
			ApplyDraftOptions(installerDraft);
		}
	}

	public void SaveDraftOptions()
	{
		if (SelectedClient != null && !_installationSucceeded)
		{
			if (_componentsSelectionPrepared)
			{
				ScheduleDraftSave();
				return;
			}
			InstallerDraft installerDraft = InstallerDraftService.Load(SelectedClient) ?? new InstallerDraft();
			installerDraft.CleanMods = CleanMods;
			installerDraft.CleanCache = CleanCache;
			installerDraft.DeleteReplays = DeleteReplays;
			installerDraft.DeleteUpdates = DeleteUpdates;
			installerDraft.DeleteOldModVersions = DeleteOldModVersions;
			installerDraft.ResetSettings = ResetSettings;
			installerDraft.RememberSelectedMods = RememberSelectedMods;
			InstallerDraftService.Save(SelectedClient, installerDraft);
		}
	}

	public void ScheduleDraftSave()
	{
		if (_componentsSelectionPrepared && !_draftSaveSuspended && !_installationSucceeded)
		{
			_draftSaveTimer.Stop();
			_draftSaveTimer.Start();
		}
	}

	public void SaveDraftNow()
	{
		if (_componentsSelectionPrepared && !_draftSaveSuspended && !_installationSucceeded && SelectedClient != null)
		{
			_draftSaveTimer.Stop();
			PmodFunctionOption pmodFunctionOption = PmodFunctions.FirstOrDefault((PmodFunctionOption option) => option.IsZoomX);
			InstallerDraftService.Save(SelectedClient, new InstallerDraft
			{
				HasSelection = true,
				PresetName = SelectedPresetName,
				SelectedComponentIds = (from component in Components.SelectMany(Flatten)
					where component.IsSelected && component.IsInstallableSelection && !component.IsHidden
					select component.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
				SelectedPmodFunctionIds = (from option in PmodFunctions
					where option.IsSelected
					select option.Id).ToList(),
				ZoomStepInputs = (pmodFunctionOption?.GetZoomStepInputs().ToList() ?? new List<string>()),
				ZoomCustomEnabled = (pmodFunctionOption?.IsCustomZoom ?? false),
				CleanMods = CleanMods,
				CleanCache = CleanCache,
				DeleteReplays = DeleteReplays,
				DeleteUpdates = DeleteUpdates,
				DeleteOldModVersions = DeleteOldModVersions,
				ResetSettings = ResetSettings,
				RememberSelectedMods = RememberSelectedMods
			});
		}
	}

	public void MarkInstallationSucceeded()
	{
		_installationSucceeded = true;
		_draftSaveTimer.Stop();
		if (SelectedClient != null)
		{
			InstallerDraftService.Clear(SelectedClient);
		}
	}

	private static IEnumerable<ModComponent> Flatten(ModComponent component)
	{
		yield return component;
		foreach (ModComponent child in component.Children)
		{
			foreach (ModComponent item in Flatten(child))
			{
				yield return item;
			}
		}
	}

	private void BtnCancel_Click(object s, RoutedEventArgs e)
	{
		if (ConfirmDialogWindow.Ask(this))
		{
			Application.Current.Shutdown();
		}
	}

	private void BtnMin_Click(object s, RoutedEventArgs e)
	{
		WindowState = WindowState.Minimized;
	}

    private void BtnTelegram_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("https://t.me/akatsuki_modpack") { UseShellExecute = true });
        }
        catch (Exception)
        {
            MessageBox.Show(this, LanguageService.IsRussian
                ? "Не удалось открыть Telegram. Адрес канала: https://t.me/akatsuki_modpack"
                : LanguageService.T("Не вдалося відкрити Telegram. Адреса каналу: https://t.me/akatsuki_modpack", "Could not open Telegram. Channel: https://t.me/akatsuki_modpack"), "AKATSUKI MOD");
        }
    }

	private void BtnClose_Click(object s, RoutedEventArgs e)
	{
		BtnCancel_Click(s, e);
	}

	private void TopBar_MouseLeftButtonDown(object s, MouseButtonEventArgs e)
	{
		if (e.ButtonState == MouseButtonState.Pressed)
		{
			DragMove();
		}
	}
    private void BtnUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage == 6) { MessageBox.Show("Дождитесь завершения установки.", "AKATSUKI MOD"); return; }
        if (SelectedClient == null) { MessageBox.Show("Выберите папку World of Tanks на втором шаге.", "AKATSUKI MOD"); return; }
        new AkatsukiUpdateWindow(this).ShowDialog();
    }
    private async Task ProbeModSourcesAsync()
    {
        try
        {
            var client = SelectedClient;
            if (client == null || !File.Exists(InstallerMemoryService.GetStateFile(client))) return;
            var roots = ComponentsConfig.Build();
            if (!InstallerMemoryService.RestoreInstalledComponents(client, roots)) return;
            var ids = AkatsukiModUpdater.Flatten(roots).Where(x => x.IsSelected).Select(x => x.Id).ToArray();
            BtnUpdate.ToolTip = "Автоматическая проверка источников установленного набора…";
            using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(90));
            var result = await Task.Run(() => new InstallerService(ExtractedDir, new Progress<(int,string)>()).ProbeSourcesAsync(ids, timeout.Token));
            if (SelectedClient == client) BtnUpdate.ToolTip = $"Проверены отдельные источники: {result.Checked}; недоступны: {result.Failed}. Нажмите, чтобы сравнить файлы и обновить свой набор. Настройки сохраняются.";
        }
        catch { BtnUpdate.ToolTip = "Автоматическая проверка не завершена. Нажмите «Обновить» для повторной проверки."; }
    }

    private async void BtnBackups_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedClient == null)
        {
            MessageBox.Show("Сначала выберите папку игры на втором шаге.", "AKATSUKI MOD");
            return;
        }
        if (System.Diagnostics.Process.GetProcessesByName("WorldOfTanks").Length != 0)
        {
            MessageBox.Show("Закройте World of Tanks перед восстановлением файлов.", "AKATSUKI MOD");
            return;
        }
        string folder = System.IO.Path.Combine(SelectedClient.Path, "AKATSUKI_Backups");
        if (!System.IO.Directory.Exists(folder))
        {
            MessageBox.Show("Резервные копии появятся после первой установки AKATSUKI MOD. Они содержат папки mods и res_mods до установки.", "AKATSUKI MOD");
            return;
        }
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Выберите snapshot.json нужной резервной копии", InitialDirectory = folder, Filter = "Резервная копия|snapshot.json" };
        if (dialog.ShowDialog(this) != true) return;
        if (MessageBox.Show("Восстановить папки модов из выбранной копии? Текущее состояние будет предварительно сохранено в новую резервную копию.", "AKATSUKI MOD", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        BtnBackups.IsEnabled = false;
        try
        {
            string result = await System.Threading.Tasks.Task.Run(() => AkatsukiBackup.Restore(SelectedClient, dialog.FileName));
            MessageBox.Show(result, "AKATSUKI MOD");
        }
        catch (Exception error) { MessageBox.Show(error.Message, "AKATSUKI MOD"); }
        finally { BtnBackups.IsEnabled = true; }
    }

}
