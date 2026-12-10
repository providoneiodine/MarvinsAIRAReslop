using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

#if ADMINBOXX

using System.Windows.Media.Imaging;

#endif

using static MarvinsAIRARefactored.Windows.MainWindow;

using UserControl = System.Windows.Controls.UserControl;

namespace MarvinsAIRARefactored.Controls;

// The always-visible page navigation: pages grouped by what the driver is doing, with the selected page's
// sections listed beneath it so long pages can be jumped through. Replaces the old hamburger overlay menu.
public partial class MairaNavigationSidebar : UserControl
{
	public static AppPage CurrentAppPage { get; private set; } = AppPage.RacingWheel;

	public abstract class Observable : INotifyPropertyChanged
	{
		public event PropertyChangedEventHandler? PropertyChanged;

		protected void Set<T>( ref T field, T value, [CallerMemberName] string? propertyName = null )
		{
			if ( !EqualityComparer<T>.Default.Equals( field, value ) )
			{
				field = value;

				PropertyChanged?.Invoke( this, new PropertyChangedEventArgs( propertyName ) );
			}
		}
	}

	public sealed class NavSection : Observable
	{
		private bool _isActive = false;

		public string Label { get; init; } = string.Empty;
		public FrameworkElement Target { get; init; } = null!;

		public bool IsActive { get => _isActive; set => Set( ref _isActive, value ); }
	}

	public sealed class NavItem : Observable
	{
		private string _displayName = string.Empty;
		private bool _isSelected = false;
		private bool _hasOutline = false;

		public AppPage AppPage { get; init; }
		public UserControl? PageUserControl { get; init; }

		// action items open a window instead of a page, so they carry their own label key
		public string? LocalizationKey { get; init; }
		public Action? OnInvoke { get; init; }

		public Func<bool>? IsVisible { get; init; }

		public ObservableCollection<NavSection> Sections { get; } = [];

		public string DisplayName { get => _displayName; set => Set( ref _displayName, value ); }
		public bool IsSelected { get => _isSelected; set => Set( ref _isSelected, value ); }
		public bool HasOutline { get => _hasOutline; set => Set( ref _hasOutline, value ); }
	}

	public sealed class NavGroup : Observable
	{
		private string _header = string.Empty;

		public string? HeaderKey { get; init; }
		public List<NavItem> AllItems { get; } = [];

		// only the items currently shown - hidden ones are removed rather than collapsed, because a collapsed
		// item still leaves a blank row under right-to-left FlowDirection
		public ObservableCollection<NavItem> Items { get; } = [];

		public string Header { get => _header; set => Set( ref _header, value ); }
	}

	public ObservableCollection<NavGroup> Groups { get; } = [];
	public ObservableCollection<NavItem> FooterItems { get; } = [];

	private readonly List<NavItem> _footerAllItems = [];

	private IEnumerable<NavItem> AllPossibleItems => Groups.SelectMany( group => group.AllItems ).Concat( _footerAllItems );
	private IEnumerable<NavItem> AllVisibleItems => Groups.SelectMany( group => group.Items ).Concat( FooterItems );

	private NavItem? _selectedItem = null;
	private ScrollViewer? _contentScrollViewer = null;

	public MairaNavigationSidebar()
	{
		InitializeComponent();

#if ADMINBOXX

		LogoImage.Source = new BitmapImage( new Uri( "pack://application:,,,/MarvinsAIRARefactored;component/Artwork/Misc/adminboxx-logo.png", UriKind.Absolute ) );
		LogoImage.Visibility = Visibility.Visible;

#endif
	}

	#region Dependency Properties

	public static readonly DependencyProperty SelectedAppPageProperty = DependencyProperty.Register( nameof( SelectedAppPage ), typeof( AppPage ), typeof( MairaNavigationSidebar ), new FrameworkPropertyMetadata( default( AppPage ), FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedAppPageChanged ) );

	public AppPage SelectedAppPage
	{
		get => (AppPage) GetValue( SelectedAppPageProperty );
		set => SetValue( SelectedAppPageProperty, value );
	}

	public static readonly DependencyProperty SelectedAppPageTextProperty = DependencyProperty.Register( nameof( SelectedAppPageText ), typeof( string ), typeof( MairaNavigationSidebar ), new PropertyMetadata( string.Empty ) );

	public string SelectedAppPageText
	{
		get => (string) GetValue( SelectedAppPageTextProperty );
		set => SetValue( SelectedAppPageTextProperty, value );
	}

	public static readonly DependencyProperty SelectedAppPageUserControlProperty = DependencyProperty.Register( nameof( SelectedAppPageUserControl ), typeof( UserControl ), typeof( MairaNavigationSidebar ), new FrameworkPropertyMetadata( null ) );

	public UserControl? SelectedAppPageUserControl
	{
		get => (UserControl?) GetValue( SelectedAppPageUserControlProperty );
		set => SetValue( SelectedAppPageUserControlProperty, value );
	}

	private static void OnSelectedAppPageChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is MairaNavigationSidebar sidebar )
		{
			sidebar.Select( (AppPage) e.NewValue );
		}
	}

	#endregion

	#region Building the menu

	private NavGroup AddGroup( string? headerKey )
	{
		var group = new NavGroup { HeaderKey = headerKey };

		Groups.Add( group );

		return group;
	}

	private static void AddPage( NavGroup group, AppPage appPage, UserControl pageUserControl, Func<bool>? isVisible = null )
	{
		group.AllItems.Add( new NavItem { AppPage = appPage, PageUserControl = pageUserControl, IsVisible = isVisible } );
	}

	private static void AddAction( NavGroup group, string localizationKey, Action onInvoke )
	{
		group.AllItems.Add( new NavItem { LocalizationKey = localizationKey, OnInvoke = onInvoke } );
	}

	private void AddFooterPage( AppPage appPage, UserControl pageUserControl )
	{
		_footerAllItems.Add( new NavItem { AppPage = appPage, PageUserControl = pageUserControl } );
	}

	// The tuning profiles manager is a modal window rather than a page; the status bar opens the same window.
	private static void OpenTuningProfilesWindow()
	{
		App.Instance!.MainWindow.OpenTuningProfilesWindow();
	}

	public void Initialize( ScrollViewer contentScrollViewer )
	{
		var app = App.Instance!;

		app.Logger.WriteLine( "[MairaNavigationSidebar] Initialize >>>" );

		var settings = MarvinsAIRARefactored.DataContext.DataContext.Instance.Settings;

		_contentScrollViewer = contentScrollViewer;
		_contentScrollViewer.ScrollChanged += ContentScrollViewer_ScrollChanged;

#if ADMINBOXX

		// AdminBoxx has only a few pages, so they sit in one plain list. The device pages stay hidden until they
		// are unlocked by typing MainWindow.DeveloperPagesUnlockSequence.
		bool DeveloperPagesUnlocked() => settings.AppDeveloperPagesUnlocked;

		var pages = AddGroup( null );

		AddPage( pages, AppPage.AdminBoxx, _adminBoxxPage );
		AddPage( pages, AppPage.TrophyBoxx, _trophyBoxxPage, DeveloperPagesUnlocked );
		AddPage( pages, AppPage.TyphoonWind, _typhoonWindPage, DeveloperPagesUnlocked );
		AddPage( pages, AppPage.GTensioner, _gTensionerPage, DeveloperPagesUnlocked );
		AddPage( pages, AppPage.AppManager, _appManagerPage );
		AddPage( pages, AppPage.AppSettings, _appSettingsPage );

#else

		// AdminBoxx is English-only
		bool IsEnglish() => settings.AppCurrentLanguageCode == "default";

		// what the driver feels through the wheel and pedals - the pages visited most
		var driving = AddGroup( "NavGroupDriving" );

		AddPage( driving, AppPage.RacingWheel, _racingWheelPage );
		AddPage( driving, AppPage.SteeringEffects, _steeringEffectsPage );
		AddPage( driving, AppPage.Pedals, _pedalsPage );
		AddPage( driving, AppPage.Accessibility, _accessibilityPage );

		var rig = AddGroup( "NavGroupRigHardware" );

		AddPage( rig, AppPage.GTensioner, _gTensionerPage );
		AddPage( rig, AppPage.TyphoonWind, _typhoonWindPage );
		AddPage( rig, AppPage.AdminBoxx, _adminBoxxPage, IsEnglish );

		var soundAndVoice = AddGroup( "NavGroupSoundAndVoice" );

		AddPage( soundAndVoice, AppPage.Sounds, _soundsPage );
		AddPage( soundAndVoice, AppPage.Commentary, _commentary );
		AddPage( soundAndVoice, AppPage.SpeechToText, _speechToTextPage );

		var simAndApps = AddGroup( "NavGroupSimAndApps" );

		AddPage( simAndApps, AppPage.Simulator, _simulatorPage );
		AddPage( simAndApps, AppPage.GameBridge, _gameBridgePage );
		AddPage( simAndApps, AppPage.Overlays, _overlaysPage );
		AddPage( simAndApps, AppPage.TradingPaints, _tradingPaintsPage );
		AddPage( simAndApps, AppPage.AppManager, _appManagerPage );

		var profilesAndSettings = AddGroup( "NavGroupProfilesAndSettings" );

		AddAction( profilesAndSettings, "TuningProfiles", OpenTuningProfilesWindow );
		AddPage( profilesAndSettings, AppPage.ControllerProfiles, _controllerProfilesPage );
		AddPage( profilesAndSettings, AppPage.AppSettings, _appSettingsPage );

		AddFooterPage( AppPage.Help, _helpPage );
		AddFooterPage( AppPage.Contribute, _contributePage );
		AddFooterPage( AppPage.Donate, _donatePage );

#endif

		UpdateMenuItemVisibility();

		// action items are not pages, so they can never be the page the app starts on
		var pageItems = AllVisibleItems.Where( item => item.OnInvoke == null ).ToList();
		var defaultItem = pageItems.FirstOrDefault( item => item.AppPage == settings.AppDefaultPage ) ?? pageItems.FirstOrDefault();

		if ( defaultItem != null )
		{
			// set directly as well, since the property-changed callback does not fire when the value is unchanged
			SelectedAppPage = defaultItem.AppPage;

			Select( defaultItem.AppPage );
		}

		app.Logger.WriteLine( "[MairaNavigationSidebar] <<< Initialize" );
	}

	// Rebuilds each group's visible items. Called when the language changes (AdminBoxx is English-only) and when
	// the AdminBoxx build's developer pages are unlocked or locked.
	public void UpdateMenuItemVisibility()
	{
		foreach ( var group in Groups )
		{
			Rebuild( group.Items, group.AllItems );
		}

		Rebuild( FooterItems, _footerAllItems );

		static void Rebuild( ObservableCollection<NavItem> shown, List<NavItem> all )
		{
			var visibleItems = all.Where( item => item.IsVisible?.Invoke() ?? true ).ToList();

			if ( !visibleItems.SequenceEqual( shown ) )
			{
				shown.Clear();

				foreach ( var item in visibleItems )
				{
					shown.Add( item );
				}
			}
		}
	}

	public void RelocalizeAppMenuItems()
	{
		var localization = MarvinsAIRARefactored.DataContext.DataContext.Instance.Localization;

		foreach ( var group in Groups )
		{
			group.Header = ( group.HeaderKey == null ) ? string.Empty : localization[ group.HeaderKey ];
		}

		foreach ( var item in AllPossibleItems )
		{
			item.DisplayName = localization[ item.LocalizationKey ?? GetLocalizationKey( item.AppPage ) ];
		}

		UpdateMenuItemVisibility();

		UpdateSelectedAppPageText();

		// section labels are localized too
		RefreshSectionsSoon();
	}

	private static string GetLocalizationKey( AppPage appPage )
	{
		// every page's label key matches its enum name
		return appPage.ToString();
	}

	public void UpdateSelectedAppPageText()
	{
		var localization = MarvinsAIRARefactored.DataContext.DataContext.Instance.Localization;

		SelectedAppPageText = localization[ GetLocalizationKey( SelectedAppPage ) ];

		Classes.HelpService.SetHelpTopic( App.Instance!.MainWindow, GetHelpTopicForAppPage( SelectedAppPage ) );
	}

	private static string? GetHelpTopicForAppPage( AppPage appPage )
	{
		return appPage switch
		{
			AppPage.RacingWheel => "advanced/racing-wheel/",
			AppPage.SteeringEffects => "advanced/steering-effects/",
			AppPage.Pedals => "advanced/pedals/",
			AppPage.ControllerProfiles => "advanced/controller-profiles/",
			AppPage.TyphoonWind => "advanced/typhoon-wind/",
			AppPage.GTensioner => "advanced/g-tensioner/",
			AppPage.Overlays => "advanced/overlays/",
			AppPage.Sounds => "advanced/sounds/",
			AppPage.Commentary => "advanced/commentary/",
			AppPage.SpeechToText => "advanced/captions/",
			AppPage.TradingPaints => "advanced/trading-paints/",
			AppPage.Accessibility => "advanced/accessibility/",
			AppPage.Simulator => "advanced/simulator/",
			AppPage.GameBridge => "advanced/game-bridge/",
			AppPage.AppManager => "advanced/app-manager/",
			AppPage.AppSettings => "advanced/app-settings/",
			_ => null
		};
	}

	#endregion

	#region Selection

	private void Select( AppPage appPage )
	{
		NavItem? match = null;

		foreach ( var item in AllPossibleItems )
		{
			// action items have no page of their own, so they never light up
			var isSelected = ( item.OnInvoke == null ) && ( item.AppPage == appPage );

			item.IsSelected = isSelected;

			if ( isSelected )
			{
				match = item;
			}
		}

		if ( match != null )
		{
			_selectedItem = match;

			SelectedAppPageUserControl = match.PageUserControl;
		}

		CurrentAppPage = appPage;

		UpdateSelectedAppPageText();

		_contentScrollViewer?.ScrollToTop();

		RefreshSectionsSoon();
	}

	private void Activate( NavItem item )
	{
		if ( item.OnInvoke != null )
		{
			item.OnInvoke();
		}
		else if ( SelectedAppPage != item.AppPage )
		{
			SelectedAppPage = item.AppPage;
		}
		else
		{
			// re-clicking the current page goes back to its top
			_contentScrollViewer?.ScrollToTop();
		}
	}

	private void Item_PreviewMouseLeftButtonUp( object sender, MouseButtonEventArgs e )
	{
		if ( ( sender is FrameworkElement element ) && ( element.DataContext is NavItem item ) )
		{
			e.Handled = true;

			Activate( item );
		}
	}

	private void Item_KeyDown( object sender, System.Windows.Input.KeyEventArgs e )
	{
		if ( ( ( e.Key == Key.Enter ) || ( e.Key == Key.Space ) ) && ( sender is FrameworkElement element ) && ( element.DataContext is NavItem item ) )
		{
			e.Handled = true;

			Activate( item );
		}
	}

	#endregion

	#region Page outline

	private void RefreshSectionsSoon()
	{
		// the page has to be laid out before its sections can be found and measured
		Dispatcher.BeginInvoke( DispatcherPriority.Loaded, new Action( RefreshSections ) );
	}

	private void RefreshSections()
	{
		foreach ( var item in AllPossibleItems )
		{
			if ( item != _selectedItem )
			{
				item.Sections.Clear();
				item.HasOutline = false;
			}
		}

		if ( ( _selectedItem == null ) || ( _selectedItem.PageUserControl == null ) )
		{
			return;
		}

		var groupBoxes = new List<MairaGroupBox>();

		FindTopLevelGroupBoxes( _selectedItem.PageUserControl, groupBoxes );

		var sections = groupBoxes
			.Where( groupBox => groupBox.IsVisible && !string.IsNullOrWhiteSpace( groupBox.Label ) )
			.Select( groupBox => new NavSection { Label = groupBox.Label, Target = groupBox } )
			.ToList();

		_selectedItem.Sections.Clear();

		foreach ( var section in sections )
		{
			_selectedItem.Sections.Add( section );
		}

		// a page with one or two sections is short enough that an outline is just noise
		_selectedItem.HasOutline = sections.Count >= 3;

		UpdateActiveSection();

		BringSelectedItemIntoView();
	}

	// keeps the selected page's row on screen when it sits below the fold (e.g. on a short window)
	private void BringSelectedItemIntoView()
	{
		var row = FindRow( this, _selectedItem );

		// the row's panel also holds its outline, so bring both on screen
		( row?.Parent as FrameworkElement ?? row )?.BringIntoView();

		static FrameworkElement? FindRow( DependencyObject parent, NavItem? item )
		{
			var childCount = VisualTreeHelper.GetChildrenCount( parent );

			for ( var childIndex = 0; childIndex < childCount; childIndex++ )
			{
				var child = VisualTreeHelper.GetChild( parent, childIndex );

				if ( ( child is Border { Name: "ItemBorder" } border ) && ( border.DataContext == item ) )
				{
					return border;
				}

				var found = FindRow( child, item );

				if ( found != null )
				{
					return found;
				}
			}

			return null;
		}
	}

	private static void FindTopLevelGroupBoxes( DependencyObject parent, List<MairaGroupBox> found )
	{
		var childCount = VisualTreeHelper.GetChildrenCount( parent );

		for ( var childIndex = 0; childIndex < childCount; childIndex++ )
		{
			var child = VisualTreeHelper.GetChild( parent, childIndex );

			if ( child is MairaGroupBox groupBox )
			{
				// nested group boxes belong to their parent's section
				groupBox.IsVisibleChanged -= GroupBox_IsVisibleChanged;
				groupBox.IsVisibleChanged += GroupBox_IsVisibleChanged;

				found.Add( groupBox );
			}
			else
			{
				FindTopLevelGroupBoxes( child, found );
			}
		}
	}

	// sections that appear or disappear (e.g. a device being connected) keep the outline in step
	private static void GroupBox_IsVisibleChanged( object sender, DependencyPropertyChangedEventArgs e )
	{
		App.Instance?.MainWindow?.NavigationSidebar.RefreshSectionsSoon();
	}

	private void Section_PreviewMouseLeftButtonUp( object sender, MouseButtonEventArgs e )
	{
		if ( ( sender is FrameworkElement element ) && ( element.DataContext is NavSection section ) )
		{
			e.Handled = true;

			ScrollToSection( section );
		}
	}

	private void Section_KeyDown( object sender, System.Windows.Input.KeyEventArgs e )
	{
		if ( ( ( e.Key == Key.Enter ) || ( e.Key == Key.Space ) ) && ( sender is FrameworkElement element ) && ( element.DataContext is NavSection section ) )
		{
			e.Handled = true;

			ScrollToSection( section );
		}
	}

	private void ScrollToSection( NavSection section )
	{
		if ( ( _contentScrollViewer == null ) || !section.Target.IsVisible )
		{
			return;
		}

		_contentScrollViewer.UpdateLayout();

		var targetTop = section.Target.TransformToAncestor( _contentScrollViewer ).Transform( new System.Windows.Point( 0, 0 ) ).Y;

		_contentScrollViewer.ScrollToVerticalOffset( _contentScrollViewer.VerticalOffset + targetTop );
	}

	private void ContentScrollViewer_ScrollChanged( object sender, ScrollChangedEventArgs e )
	{
		UpdateActiveSection();
	}

	// highlights the last section whose header has reached the top of the view
	private void UpdateActiveSection()
	{
		if ( ( _selectedItem == null ) || ( _contentScrollViewer == null ) || ( _selectedItem.Sections.Count == 0 ) )
		{
			return;
		}

		var threshold = Math.Min( 120, _contentScrollViewer.ViewportHeight / 3 );
		var atBottom = ( _contentScrollViewer.ScrollableHeight > 0 ) && ( _contentScrollViewer.VerticalOffset >= _contentScrollViewer.ScrollableHeight - 1 );

		NavSection? active = _selectedItem.Sections[ 0 ];

		foreach ( var section in _selectedItem.Sections )
		{
			if ( !section.Target.IsVisible || !_contentScrollViewer.IsAncestorOf( section.Target ) )
			{
				continue;
			}

			var top = section.Target.TransformToAncestor( _contentScrollViewer ).Transform( new System.Windows.Point( 0, 0 ) ).Y;

			if ( atBottom || ( top <= threshold ) )
			{
				active = section;
			}
		}

		foreach ( var section in _selectedItem.Sections )
		{
			section.IsActive = section == active;
		}
	}

	#endregion
}
