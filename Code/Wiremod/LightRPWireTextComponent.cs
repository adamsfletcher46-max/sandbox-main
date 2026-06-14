using Sandbox;
using Sandbox.Wiremod;
using System;

public sealed class LightRPWireTextComponent : LightRPWireNode
{
	public TextRenderer TextRenderer;
	public BoxCollider TextCollider;

	[Sync, Property] public string Text { get; set; } = "LightRP Text";
	[Sync, Property] public Color TextColor { get; set; } = Color.White;

	[Sync, Property, Range( 8f, 500f, 1f )]
	public float FontSize { get; set; } = 120f;

	[Sync, Property] public bool Italic { get; set; } = false;

	[Sync, Property, Range( 100, 900, 100 )]
	public int FontWeight { get; set; } = 800;

	[Sync, Property] public bool Outline { get; set; } = true;
	[Sync, Property] public Color OutlineColor { get; set; } = Color.Black;

	[Sync, Property, Range( 0f, 10f, 0.5f )]
	public float OutlineSize { get; set; } = 2.5f;

	[Sync, Property] public bool VisibleState { get; set; } = true;

	[Sync, Property] public bool ColliderEnabled { get; set; } = true;

	private string LastAppliedText = "";
	private Color LastAppliedColor = Color.Transparent;
	private float LastAppliedFontSize = -1f;
	private bool LastAppliedItalic;
	private int LastAppliedFontWeight = -1;
	private bool LastAppliedOutline;
	private Color LastAppliedOutlineColor = Color.Transparent;
	private float LastAppliedOutlineSize = -1f;
	private bool LastAppliedVisible;
	private bool LastAppliedColliderEnabled;

	protected override void OnStart()
	{
		RegisterInput( "Text", LightRPWireValueType.String, OnTextInput );
		RegisterInput( "Visible", LightRPWireValueType.Bool, OnVisibleInput );
		RegisterInput( "Size", LightRPWireValueType.Number, OnSizeInput );

		EnsureComponents();
		ApplyVisuals( true );
	}

	protected override void OnUpdate()
	{
		EnsureComponents();
		ApplyVisuals( false );
	}

	private void EnsureComponents()
	{
		if ( !TextRenderer.IsValid() )
		{
			TextRenderer = Components.Get<TextRenderer>();

			if ( !TextRenderer.IsValid() )
				TextRenderer = Components.Create<TextRenderer>();
		}

		if ( !ColliderEnabled )
		{
			if ( TextCollider.IsValid() )
				TextCollider.Enabled = false;

			return;
		}

		if ( !TextCollider.IsValid() )
		{
			TextCollider = Components.Get<BoxCollider>();

			if ( !TextCollider.IsValid() )
				TextCollider = Components.Create<BoxCollider>();
		}
	}

	private void ApplyVisuals( bool force )
	{
		if ( !TextRenderer.IsValid() )
			return;

		var cleanText = string.IsNullOrWhiteSpace( Text ) ? "LightRP Text" : Text;
		var cleanSize = Math.Clamp( FontSize, 8f, 500f );
		var cleanWeight = Math.Clamp( FontWeight, 100, 900 );
		var cleanOutlineSize = Math.Clamp( OutlineSize, 0f, 10f );

		if (
			!force &&
			cleanText == LastAppliedText &&
			TextColor == LastAppliedColor &&
			Math.Abs( cleanSize - LastAppliedFontSize ) < 0.001f &&
			Italic == LastAppliedItalic &&
			cleanWeight == LastAppliedFontWeight &&
			Outline == LastAppliedOutline &&
			OutlineColor == LastAppliedOutlineColor &&
			Math.Abs( cleanOutlineSize - LastAppliedOutlineSize ) < 0.001f &&
			VisibleState == LastAppliedVisible &&
			ColliderEnabled == LastAppliedColliderEnabled
		)
		{
			return;
		}

		GameObject.Name = $"Wire Text ({cleanText})";

		TextRenderer.Enabled = VisibleState;
		TextRenderer.Scale = 0.08f;
		TextRenderer.TextScope = TextRenderer.TextScope with
		{
			Text = cleanText,
			TextColor = TextColor,
			FontSize = cleanSize,
			FontItalic = Italic,
			FontWeight = cleanWeight,
			Outline = new TextRendering.Outline
			{
				Enabled = Outline && cleanOutlineSize > 0f,
				Color = OutlineColor,
				Size = cleanOutlineSize
			}
		};

		UpdateCollider( cleanText, cleanSize );

		LastAppliedText = cleanText;
		LastAppliedColor = TextColor;
		LastAppliedFontSize = cleanSize;
		LastAppliedItalic = Italic;
		LastAppliedFontWeight = cleanWeight;
		LastAppliedOutline = Outline;
		LastAppliedOutlineColor = OutlineColor;
		LastAppliedOutlineSize = cleanOutlineSize;
		LastAppliedVisible = VisibleState;
		LastAppliedColliderEnabled = ColliderEnabled;
	}

	private void UpdateCollider( string cleanText, float cleanSize )
	{
		if ( !TextCollider.IsValid() )
			return;

		TextCollider.Enabled = ColliderEnabled && VisibleState;

		if ( !TextCollider.Enabled )
			return;

		var longestLine = 1;
		var lines = cleanText.Split( '\n' );
		var lineCount = Math.Max( 1, lines.Length );

		foreach ( var line in lines )
			longestLine = Math.Max( longestLine, line.Length );

		TextCollider.Scale = new Vector3(
			0.5f,
			Math.Max( 8f, longestLine * cleanSize * 0.05f ),
			Math.Max( 4f, lineCount * cleanSize * 0.12f )
		);

		TextCollider.Center = Vector3.Zero;
	}

	public void ApplySettings(
		string text,
		Color textColor,
		float fontSize,
		bool italic,
		int fontWeight,
		bool outline,
		Color outlineColor,
		float outlineSize,
		bool visible,
		bool colliderEnabled = true
	)
	{
		Text = string.IsNullOrWhiteSpace( text ) ? "LightRP Text" : text;
		TextColor = textColor;
		FontSize = Math.Clamp( fontSize, 8f, 500f );
		Italic = italic;
		FontWeight = Math.Clamp( fontWeight, 100, 900 );
		Outline = outline;
		OutlineColor = outlineColor;
		OutlineSize = Math.Clamp( outlineSize, 0f, 10f );
		VisibleState = visible;
		ColliderEnabled = colliderEnabled;

		EnsureComponents();
		ApplyVisuals( true );
	}

	private void OnTextInput( object? value )
	{
		if ( value == null )
			return;

		Text = value.ToString() ?? "";
		ApplyVisuals( true );
	}

	private void OnVisibleInput( object? value )
	{
		if ( value is not bool visible )
			return;

		VisibleState = visible;
		ApplyVisuals( true );
	}

	private void OnSizeInput( object? value )
	{
		if ( value is int intValue )
		{
			FontSize = Math.Clamp( intValue, 8f, 500f );
			ApplyVisuals( true );
			return;
		}

		if ( value is float floatValue )
		{
			FontSize = Math.Clamp( floatValue, 8f, 500f );
			ApplyVisuals( true );
			return;
		}

		if ( value is double doubleValue )
		{
			FontSize = Math.Clamp( (float)doubleValue, 8f, 500f );
			ApplyVisuals( true );
		}
	}
}
