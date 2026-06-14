namespace LightRP;

using Sandbox.UI;
using System;

public class LightRPChatTextEntry : TextEntry
{
	public Action OnSubmit;
	public Action OnToggleMode;
	public Action OnClose;

	public override void OnButtonTyped( ButtonEvent e )
	{
		ClearNativeChatInputs();

		if ( !e.Pressed )
			return;

		var button = e.Button.ToString().ToLower();

		if ( button.Contains( "enter" ) )
		{
			ClearNativeChatInputs();
			e.StopPropagation = true;
			OnSubmit?.Invoke();
			ClearNativeChatInputs();
			return;
		}

		if ( button.Contains( "tab" ) )
		{
			ClearNativeChatInputs();
			e.StopPropagation = true;
			OnToggleMode?.Invoke();
			ClearNativeChatInputs();
			return;
		}

		if ( button.Contains( "escape" ) )
		{
			ClearNativeChatInputs();
			e.StopPropagation = true;
			OnClose?.Invoke();
			ClearNativeChatInputs();
			return;
		}

		base.OnButtonTyped( e );
	}

	static void ClearNativeChatInputs()
	{
		Input.Clear( "chat" );
		Input.Clear( "Chat" );
		Input.Clear( "messagemode" );
		Input.Clear( "messagemode2" );
		Input.Clear( "MessageMode" );
		Input.Clear( "MessageMode2" );
		Input.Clear( "openchat" );
		Input.Clear( "OpenChat" );
		Input.Clear( "say" );
		Input.Clear( "Say" );
	}
}
