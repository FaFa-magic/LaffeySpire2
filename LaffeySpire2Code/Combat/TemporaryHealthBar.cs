using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace LaffeySpire2.LaffeySpire2Code.Combat;

public static class TemporaryHealthBar
{
	private static readonly ConditionalWeakTable<NHealthBar, Overlay> Overlays = new();
	private static readonly Color[] ColorsByLayer =
	[
		new("FF912B"),
		new("FFD84A"),
		new("50C878"),
		new("389CFF"),
		new("5348C7"),
		new("A855D6"),
		new("F1373E")
	];

	public static void Refresh(NHealthBar bar, Creature? creature, Control? foreground, MegaLabel? label)
	{
		int amount = creature == null ? 0 : TemporaryHealth.Get(creature);
		if (amount <= 0 || creature!.MaxHp <= 0 || creature.HpDisplay.IsInfinite())
		{
			if (Overlays.TryGetValue(bar, out Overlay? existing))
				existing.Root.Visible = false;
			return;
		}

		if (label != null && creature.HpDisplay.ShowsNumbers())
			label.SetTextAutoSize(TemporaryHealth.Format(creature.CurrentHp, amount, creature.MaxHp));
		if (foreground is not NinePatchRect template || template.GetParent() is not Control parent)
			return;

		Overlay overlay = Overlays.GetValue(bar, _ => new Overlay(parent, template));
		TemporaryHealthLayers layers = TemporaryHealth.GetLayers(amount, creature.MaxHp);
		overlay.Root.Visible = true;
		parent.MoveChild(overlay.Root, parent.GetChildCount() - 1);
		overlay.Background.Visible = layers.HasBackground;
		overlay.Background.SelfModulate = ColorsByLayer[layers.BackgroundColorIndex];
		overlay.Fill.SelfModulate = ColorsByLayer[layers.ColorIndex];
		overlay.Clip.AnchorRight = layers.Fill;
	}

	private sealed class Overlay
	{
		public Control Root { get; }
		public NinePatchRect Background { get; }
		public Control Clip { get; }
		public NinePatchRect Fill { get; }

		public Overlay(Control parent, NinePatchRect template)
		{
			Root = Container("LaffeyTemporaryHealth");
			parent.AddChild(Root);
			Background = Segment(template, "PreviousLayer");
			Root.AddChild(Background);
			Clip = Container("CurrentLayerClip");
			Clip.ClipContents = true;
			Root.AddChild(Clip);
			Fill = Segment(template, "CurrentLayer");
			Clip.AddChild(Fill);
		}

		private static Control Container(string name)
		{
			Control node = new() { Name = name, MouseFilter = Control.MouseFilterEnum.Ignore };
			node.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
			return node;
		}

		private static NinePatchRect Segment(NinePatchRect template, string name)
		{
			NinePatchRect node = (NinePatchRect)template.Duplicate();
			node.Name = name;
			node.Visible = true;
			node.Modulate = Colors.White;
			node.SelfModulate = Colors.White;
			node.Material = null;
			node.ZIndex = 0;
			node.MouseFilter = Control.MouseFilterEnum.Ignore;
			node.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
			node.OffsetTop = template.OffsetTop;
			node.OffsetBottom = template.OffsetBottom;
			return node;
		}
	}
}
