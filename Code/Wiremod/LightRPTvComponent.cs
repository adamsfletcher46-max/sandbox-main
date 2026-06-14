using Sandbox;
using Sandbox.Npcs;
using Sandbox.Wiremod;
using System;
using System.Linq;

namespace LightRP;

public readonly record struct LightRPYouTubePlaybackTarget( string VideoId, string PlaylistId );

public static class LightRPTvMixer
{
	[ConVar( "light_rp_tv_volume" )]
	public static float TvVolume { get; set; } = 1.0f;

	public static int GetEmbedVolume()
	{
		var volume = Math.Clamp( (int)MathF.Round( 100f * Math.Clamp( TvVolume, 0f, 1f ) ), 0, 100 );

		if ( volume <= 0 )
			volume = 100;

		return volume;
	}
}

public sealed class LightRPTvComponent : Sandbox.Component
{
	private const string TvModel = "pr/largetv.vmdl";

	private static readonly Vector3 ScreenLocalPosition = new( 0f, 4f, 34.5f );
	private static readonly Rotation ScreenLocalRotation = Rotation.FromYaw( 90f );
	private static readonly Vector3 ScreenLocalScale = new( 1.7f, 1.7f, 1.7f );

	public ModelRenderer ModelRenderer;
	public Sandbox.WorldPanel ScreenPanel;
	public BoxCollider Collider;

	public string OwnerSteamId { get; set; } = "";
	public string CurrentVideoId { get; set; } = "";
	public string CurrentPlaylistId { get; set; } = "";
	public int StartOffsetSeconds { get; set; }
	public bool IsPoweredOn { get; set; } = true;
	public TimeSince TimeSinceVideoStarted { get; set; }

	private int LastEmbedVolume = -1;

	protected override void OnStart()
	{
		EnsureComponents();
		ApplyPlaybackState();
	}

	protected override void OnUpdate()
	{
		EnsureComponents();
		ApplyPlaybackState();

		var volume = LightRPTvMixer.GetEmbedVolume();

		if ( volume != LastEmbedVolume )
		{
			LastEmbedVolume = volume;
			ForceScreenRefresh();
		}
	}

	private void EnsureComponents()
	{
		if ( !ModelRenderer.IsValid() )
		{
			ModelRenderer = Components.Get<ModelRenderer>();

			if ( !ModelRenderer.IsValid() )
				ModelRenderer = Components.Create<ModelRenderer>();

			ModelRenderer.Model = Model.Load( TvModel );
			ModelRenderer.Tint = Color.White;
		}

		if ( !Collider.IsValid() )
		{
			Collider = Components.Get<BoxCollider>();

			if ( !Collider.IsValid() )
				Collider = Components.Create<BoxCollider>();

			Collider.Scale = new Vector3( 50f, 8f, 36f );
			Collider.Center = new Vector3( 0f, 0f, 25f );
		}

		var screenObject = GameObject.Children.FirstOrDefault( x => x.Name == "LightRP TV Screen" );

		if ( !screenObject.IsValid() )
		{
			screenObject = new GameObject( true, "LightRP TV Screen" );
			screenObject.SetParent( GameObject );
		}

		screenObject.Transform.LocalPosition = ScreenLocalPosition;
		screenObject.Transform.LocalRotation = ScreenLocalRotation;
		screenObject.Transform.LocalScale = ScreenLocalScale;

		if ( !ScreenPanel.IsValid() )
			ScreenPanel = screenObject.Components.Get<WorldPanel>();

		if ( !ScreenPanel.IsValid() )
			ScreenPanel = screenObject.Components.Create<WorldPanel>();

		ScreenPanel.PanelSize = new Vector2( 1280f, 720f );
		ScreenPanel.RenderScale = 0.75f;
		ScreenPanel.InteractionRange = 1000f;
		ScreenPanel.LookAtCamera = false;
		ScreenPanel.Enabled = true;

		if ( !screenObject.Components.Get<LightRP.LightRPTvScreen>().IsValid() )
			screenObject.Components.Create<LightRP.LightRPTvScreen>();
	}

	private void ApplyPlaybackState()
	{
		if ( !ScreenPanel.IsValid() )
			return;

		ScreenPanel.Enabled = true;
	}

	public string GetEmbedUrl()
	{
		return GetEmbedUrl( LightRPTvMixer.GetEmbedVolume(), false );
	}

	public string GetEmbedUrl( int volumeOverride, bool useLiveStart )
	{
		if ( !IsPoweredOn )
			return "";

		if ( string.IsNullOrWhiteSpace( CurrentVideoId ) && string.IsNullOrWhiteSpace( CurrentPlaylistId ) )
			return "";

		var start = useLiveStart
			? Math.Clamp( StartOffsetSeconds + (int)TimeSinceVideoStarted, 0, 100000 )
			: Math.Clamp( StartOffsetSeconds, 0, 100000 );

		var volume = Math.Clamp( volumeOverride, 0, 100 );

		var videoParam = string.IsNullOrWhiteSpace( CurrentVideoId )
			? ""
			: $"videoId={Uri.EscapeDataString( CurrentVideoId )}&";

		var playlistParam = string.IsNullOrWhiteSpace( CurrentPlaylistId )
			? ""
			: $"&playlistId={Uri.EscapeDataString( CurrentPlaylistId )}";

		return $"https://dxrp.net/embed/youtube?{videoParam}volume={volume}&start={start}{playlistParam}";
	}

	public void ApplyPlayback( string videoId, string playlistId, int offsetSeconds, bool poweredOn )
	{
		CurrentVideoId = videoId ?? "";
		CurrentPlaylistId = playlistId ?? "";
		StartOffsetSeconds = Math.Clamp( offsetSeconds, 0, 10000 );
		TimeSinceVideoStarted = 0;
		IsPoweredOn = poweredOn;
		LastEmbedVolume = LightRPTvMixer.GetEmbedVolume();

		ApplyPlaybackState();
		ForceScreenRefresh();
	}

	public void StopPlayback()
	{
		CurrentVideoId = "";
		CurrentPlaylistId = "";
		StartOffsetSeconds = 0;
		TimeSinceVideoStarted = 0;

		ApplyPlaybackState();
		ForceScreenRefresh();
	}

	private void ForceScreenRefresh()
	{
		var screen = GameObject.Children.FirstOrDefault( x => x.Name == "LightRP TV Screen" );

		if ( !screen.IsValid() )
			return;

		var screenComponent = screen.Components.Get<LightRP.LightRPTvScreen>();

		if ( screenComponent.IsValid() )
			screenComponent.ForceRefresh();
	}

	public static GameObject SpawnTv( Vector3 eyePosition, Rotation eyeRotation, string ownerSteamId )
	{
		var tvObject = new GameObject( false, "LightRP YouTube TV" );

		tvObject.Tags.Add( "removable" );
		tvObject.Tags.Add( "undo" );
		tvObject.Tags.Add( "solid" );
		tvObject.Tags.Add( "tv" );

		var forward = eyeRotation.Forward;
		var flatForward = forward.WithZ( 0f );

		if ( flatForward.Length < 0.01f )
			flatForward = Vector3.Forward;

		flatForward = flatForward.Normal;

		var spawnPosition = eyePosition + flatForward * 110f;
		spawnPosition.z -= 10f;

		tvObject.WorldPosition = spawnPosition;
		tvObject.WorldRotation = Rotation.LookAt( -flatForward );

		var tv = tvObject.AddComponent<LightRPTvComponent>();
		tv.OwnerSteamId = ownerSteamId ?? "";

		var body = tvObject.AddComponent<Rigidbody>();
		body.MotionEnabled = false;
		body.Gravity = false;

		tvObject.NetworkSpawn( true, null );

		tvObject.WorldPosition = spawnPosition;
		tvObject.WorldRotation = Rotation.LookAt( -flatForward );

		return tvObject;
	}
}

public static class LightRPTvRpc
{
	[Rpc.Host]
	public static void RequestPlayTv( GameObject tvObject, string videoId, string playlistId, int offsetSeconds )
	{
		var tv = FindTv( tvObject );

		if ( tv == null )
		{
			Log.Warning( "[LightRP TV] Could not find TV component on host." );
			return;
		}

		videoId = string.IsNullOrWhiteSpace( videoId ) ? "" : videoId.Trim();
		playlistId = string.IsNullOrWhiteSpace( playlistId ) ? "" : playlistId.Trim();

		if ( string.IsNullOrWhiteSpace( videoId ) && string.IsNullOrWhiteSpace( playlistId ) )
			return;

		if ( !string.IsNullOrWhiteSpace( videoId ) && !LightRPYouTubeApiClient.IsValidYouTubeVideoId( videoId ) )
			return;

		if ( !string.IsNullOrWhiteSpace( playlistId ) && !LightRPYouTubeApiClient.IsValidYouTubePlaylistId( playlistId ) )
			return;

		offsetSeconds = Math.Clamp( offsetSeconds, 0, 10000 );

		tv.ApplyPlayback( videoId, playlistId, offsetSeconds, true );
		ApplyTvState( tv.GameObject, videoId, playlistId, offsetSeconds, true );

		Log.Info( $"[LightRP TV] Playing YouTube video={videoId} playlist={playlistId} offset={offsetSeconds}." );
	}

	[Rpc.Host]
	public static void RequestStopTv( GameObject tvObject )
	{
		var tv = FindTv( tvObject );

		if ( tv == null )
		{
			Log.Warning( "[LightRP TV] Could not find TV component on host." );
			return;
		}

		tv.StopPlayback();
		ApplyTvState( tv.GameObject, "", "", 0, true );

		Log.Info( "[LightRP TV] Stopped playback." );
	}

	[Rpc.Broadcast]
	public static void ApplyTvState( GameObject tvObject, string videoId, string playlistId, int offsetSeconds, bool poweredOn )
	{
		var tv = FindTv( tvObject );

		if ( tv == null )
			return;

		tv.ApplyPlayback( videoId, playlistId, offsetSeconds, poweredOn );
	}

	private static LightRPTvComponent FindTv( GameObject tvObject )
	{
		if ( !tvObject.IsValid() )
			return null;

		var tv = tvObject.GetComponentInChildren<LightRPTvComponent>( true );

		if ( tv == null )
			tv = tvObject.GetComponentInParent<LightRPTvComponent>();

		if ( tv == null && tvObject.Network.RootGameObject.IsValid() )
			tv = tvObject.Network.RootGameObject.GetComponentInChildren<LightRPTvComponent>( true );

		return tv;
	}
}
