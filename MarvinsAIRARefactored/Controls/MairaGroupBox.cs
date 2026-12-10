
using System.Windows;
using System.Windows.Controls;

namespace MarvinsAIRARefactored.Controls;

public class MairaGroupBox : HeaderedContentControl
{
	static MairaGroupBox()
	{
		DefaultStyleKeyProperty.OverrideMetadata( typeof( MairaGroupBox ), new FrameworkPropertyMetadata( typeof( MairaGroupBox ) ) );
	}

	#region Dependency Properties

	public static readonly DependencyProperty LabelProperty = DependencyProperty.Register( nameof( Label ), typeof( string ), typeof( MairaGroupBox ), new PropertyMetadata( string.Empty ) );

	public string Label
	{
		get => (string) GetValue( LabelProperty );
		set => SetValue( LabelProperty, value );
	}

	public static readonly DependencyProperty SubLabelProperty = DependencyProperty.Register( nameof( SubLabel ), typeof( string ), typeof( MairaGroupBox ), new PropertyMetadata( string.Empty ) );

	public string SubLabel
	{
		get => (string) GetValue( SubLabelProperty );
		set => SetValue( SubLabelProperty, value );
	}

	#endregion
}
