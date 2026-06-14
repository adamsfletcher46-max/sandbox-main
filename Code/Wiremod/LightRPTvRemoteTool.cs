using Sandbox;
using System;
using System.Collections.Generic;

namespace LightRP;

[Icon( "📺" )]
[Title( "TV Remote" )]
[ClassName( "tv_remote" )]
[Group( "LightRP Wire" )]
public sealed class LightRPTvRemoteTool : ToolMode
{
	[Property, Title( "YouTube URL / Video ID / Playlist" )]
	public string Video { get; set; } = "dQw4w9WgXcQ";

	[Property, Title( "Video Offset Seconds" ), Range( 0, 10000, 1 )]
	public int VideoOffset { get; set; } = 0;

	public override string Description => "Aim at a LightRP TV to play or stop YouTube.";
	public override string PrimaryAction => "Play YouTube";
	public override string SecondaryAction => "Stop TV";

	public override void OnControl()
	{
		base.OnControl();

		var select = TraceSelect();

		IsValidState = select.IsValid();

		if ( !IsValidState )
			return;

		if ( Input.Pressed( "attack1" ) )
		{
			var target = ParseYouTubePlaybackTarget( Video );

			if ( target == null )
			{
				Log.Warning( "[LightRP TV] Invalid YouTube URL or video ID." );
				return;
			}

			LightRPTvRpc.RequestPlayTv(
				select.GameObject,
				target.Value.VideoId,
				target.Value.PlaylistId,
				VideoOffset
			);

			ShootEffects( select );
		}

		if ( Input.Pressed( "attack2" ) )
		{
			LightRPTvRpc.RequestStopTv( select.GameObject );
			ShootEffects( select );
		}
	}

	public static LightRPYouTubePlaybackTarget? ParseYouTubePlaybackTarget( string input )
	{
		if ( string.IsNullOrWhiteSpace( input ) )
			return null;

		var trimmedInput = input.Trim();

		if ( trimmedInput.Length == 11 && !trimmedInput.Contains( "/" ) && !trimmedInput.Contains( "?" ) )
			return new LightRPYouTubePlaybackTarget( trimmedInput, "" );

		if ( !Uri.TryCreate( trimmedInput, UriKind.Absolute, out var uri ) )
			return null;

		var query = ParseQuery( uri.Query );
		query.TryGetValue( "v", out var videoId );
		query.TryGetValue( "list", out var playlistId );

		videoId ??= "";
		playlistId ??= "";

		if ( uri.Host.Contains( "youtu.be", StringComparison.OrdinalIgnoreCase ) )
		{
			var path = uri.AbsolutePath.TrimStart( '/' );

			if ( path.Length >= 11 )
				videoId = path[..11];
		}

		if (
			uri.AbsolutePath.Contains( "/embed/", StringComparison.OrdinalIgnoreCase ) ||
			uri.AbsolutePath.Contains( "/v/", StringComparison.OrdinalIgnoreCase ) ||
			uri.AbsolutePath.Contains( "/shorts/", StringComparison.OrdinalIgnoreCase )
		)
		{
			var segments = uri.AbsolutePath.Split( new[] { '/' }, StringSplitOptions.RemoveEmptyEntries );

			if ( segments.Length > 0 && segments[^1].Length >= 11 )
				videoId = segments[^1][..11];
		}

		if ( !string.IsNullOrWhiteSpace( videoId ) && videoId.Length > 11 )
			videoId = videoId[..11];

		if ( string.IsNullOrWhiteSpace( videoId ) && string.IsNullOrWhiteSpace( playlistId ) )
			return null;

		return new LightRPYouTubePlaybackTarget( videoId, playlistId );
	}

	private static Dictionary<string, string> ParseQuery( string query )
	{
		var values = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );

		if ( string.IsNullOrWhiteSpace( query ) )
			return values;

		query = query.TrimStart( '?' );

		foreach ( var pair in query.Split( '&', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var split = pair.Split( '=', 2 );

			if ( split.Length == 0 )
				continue;

			var key = Uri.UnescapeDataString( split[0] );

			if ( string.IsNullOrWhiteSpace( key ) )
				continue;

			var value = split.Length > 1 ? Uri.UnescapeDataString( split[1] ) : "";
			values[key] = value;
		}

		return values;
	}
}
