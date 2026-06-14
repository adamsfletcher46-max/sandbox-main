using Sandbox.Npcs;

[Icon( "🧨" )]
[Title( "#tool.name.remover" )]
[ClassName( "remover" )]
[Group( "#tool.group.tools" )]
public class Remover : ToolMode
{
	public override bool TraceHitboxes => true;
	public override string Description => "#tool.hint.remover.description";

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => "#tool.hint.remover.remove", OnRemove );
	}

	bool CanDestroy( GameObject go )
	{
		if ( !go.IsValid() )
			return false;

		if ( go.Tags.Contains( "removable" ) )
			return true;

		if ( go.Components.Get<LightRP.LightRPMoneyPrinter>( FindMode.EverythingInSelfAndAncestors ) != null )
			return true;

		if ( go.Components.Get<LightRP.LightRPMoneyPrinter>( FindMode.EverythingInSelfAndDescendants ) != null )
			return true;

		return false;
	}

	GameObject ResolveRemoveTarget( GameObject hitObject )
	{
		if ( !hitObject.IsValid() )
			return null;

		var printer = hitObject.Components.Get<LightRP.LightRPMoneyPrinter>( FindMode.EverythingInSelfAndAncestors );

		if ( printer == null )
			printer = hitObject.Components.Get<LightRP.LightRPMoneyPrinter>( FindMode.EverythingInSelfAndDescendants );

		if ( printer != null && printer.GameObject.IsValid() )
		{
			var printerRoot = printer.GameObject.Network.RootGameObject;

			if ( printerRoot.IsValid() )
				return printerRoot;

			return printer.GameObject;
		}

		var root = hitObject.Network.RootGameObject;

		if ( root.IsValid() )
			return root;

		return hitObject;
	}

	void OnRemove()
	{
		var select = TraceSelect();

		if ( !select.IsValid() )
			return;

		var target = ResolveRemoveTarget( select.GameObject );

		if ( !target.IsValid() )
			return;

		if ( !CanDestroy( target ) )
			return;

		Remove( target );
		ShootEffects( select );
	}

	[Rpc.Host]
	public void Remove( GameObject go )
	{
		go = ResolveRemoveTarget( go );

		if ( !go.IsValid() )
			return;

		if ( !CanDestroy( go ) )
			return;

		if ( go.IsProxy )
			return;

		go.Destroy();
	}
}
