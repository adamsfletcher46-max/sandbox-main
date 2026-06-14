using Sandbox;
using System;

[Icon( "📐" )]
[Title( "Ruler" )]
[ClassName( "light_rp_ruler" )]
[Group( "LightRP Wire" )]
public sealed class LightRPRulerTool : ToolMode
{
	[Property, Title( "Round Distance" )]
	public bool RoundDistance { get; set; } = true;

	[Property, Title( "Show Metric" )]
	public bool ShowMetric { get; set; } = true;

	public override string Description => "Measure distance between two points.";
	public override string PrimaryAction => FirstPointSet ? "Set End Point" : "Set Start Point";
	public override string SecondaryAction => "Clear Measurement";
	public override string ReloadAction => "Clear Measurement";

	private bool FirstPointSet;
	private Vector3 FirstPoint;
	private Vector3 LastSecondPoint;
	private float LastDistance;

	public override void OnControl()
	{
		base.OnControl();

		if ( Input.Down( "menu" ) || Input.Pressed( "menu" ) )
		{
			IsValidState = false;
			return;
		}

		var eye = Player.EyeTransform;

		var trace = Scene.Trace
			.Ray( eye.Position, eye.Position + eye.Forward * 5000f )
			.WithoutTags( "player" )
			.Run();

		IsValidState = trace.Hit;

		if ( Input.Pressed( "attack2" ) || Input.Pressed( "reload" ) )
		{
			ClearMeasurement();
			return;
		}

		if ( !trace.Hit )
			return;

		if ( FirstPointSet )
		{
			LastSecondPoint = trace.EndPosition;
			LastDistance = FirstPoint.Distance( LastSecondPoint );
			DrawMeasurement( FirstPoint, LastSecondPoint, LastDistance, true );
		}

		if ( !Input.Pressed( "attack1" ) )
			return;

		if ( !FirstPointSet )
		{
			FirstPoint = trace.EndPosition;
			FirstPointSet = true;
			LastSecondPoint = FirstPoint;
			LastDistance = 0f;
			Log.Info( $"[LightRP Ruler] Start point set: {FormatVector( FirstPoint )}" );
			return;
		}

		LastSecondPoint = trace.EndPosition;
		LastDistance = FirstPoint.Distance( LastSecondPoint );

		Log.Info( $"[LightRP Ruler] Distance: {FormatDistance( LastDistance )} | From {FormatVector( FirstPoint )} to {FormatVector( LastSecondPoint )}" );
		FirstPointSet = false;
	}

	private void DrawMeasurement( Vector3 start, Vector3 end, float distance, bool live )
	{
		Gizmo.Draw.Line( start, end );

		Gizmo.Draw.SolidSphere( start, 2.5f );
		Gizmo.Draw.SolidSphere( end, 2.5f );

		var midpoint = (start + end) * 0.5f;
		Gizmo.Draw.ScreenText( FormatDistance( distance ), midpoint );
	}

	private void ClearMeasurement()
	{
		FirstPointSet = false;
		LastDistance = 0f;
		Log.Info( "[LightRP Ruler] Measurement cleared." );
	}

	private string FormatDistance( float distance )
	{
		var displayDistance = RoundDistance ? MathF.Round( distance ) : MathF.Round( distance * 100f ) / 100f;

		if ( !ShowMetric )
			return $"{displayDistance} units";

		var metres = MathF.Round( (distance / 39.37f) * 100f ) / 100f;

		return $"{displayDistance} units / {metres} m";
	}

	private static string FormatVector( Vector3 value )
	{
		return $"{MathF.Round( value.x )}, {MathF.Round( value.y )}, {MathF.Round( value.z )}";
	}
}
