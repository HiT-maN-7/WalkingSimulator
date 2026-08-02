using Godot;
using SmolProject.World;

namespace SmolProject.UI;

/// <summary>
/// The journal. A list of the places found so far with the line of text each one
/// earned, plus the ones still missing shown as blanks — enough to suggest there
/// is more town without telling you where.
/// </summary>
public partial class JournalScreen : Control
{
	private PanelContainer _panel = null!;
	private VBoxContainer _list = null!;
	private Label _counter = null!;
	private bool _open;

	public bool IsOpen => _open;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsPreset(LayoutPreset.FullRect);
		Visible = false;

		var dim = new ColorRect { Color = new Color(0.02f, 0.02f, 0.04f, 0.55f), MouseFilter = MouseFilterEnum.Ignore };
		dim.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(dim);

		_panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
		_panel.SetAnchorsAndOffsetsPreset(LayoutPreset.Center, LayoutPresetMode.KeepSize);
		_panel.CustomMinimumSize = new Vector2(720, 560);
		_panel.OffsetLeft = -360f;
		_panel.OffsetRight = 360f;
		_panel.OffsetTop = -280f;
		_panel.OffsetBottom = 280f;
		_panel.AddThemeStyleboxOverride("panel", GameHud.Card());
		AddChild(_panel);

		var margin = new MarginContainer();
		foreach (var side in new[] { "left", "right" })
		{
			margin.AddThemeConstantOverride($"margin_{side}", 34);
		}

		margin.AddThemeConstantOverride("margin_top", 26);
		margin.AddThemeConstantOverride("margin_bottom", 26);
		_panel.AddChild(margin);

		var root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 12);
		margin.AddChild(root);

		root.AddChild(GameHud.MakeLabel("Places", 28, new Color(0.96f, 0.94f, 0.92f)));
		_counter = GameHud.MakeLabel("", 15, new Color(0.85f, 0.83f, 0.85f, 0.7f));
		root.AddChild(_counter);

		var scroll = new ScrollContainer
		{
			CustomMinimumSize = new Vector2(650, 420),
			HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
		};
		root.AddChild(scroll);

		_list = new VBoxContainer();
		_list.AddThemeConstantOverride("separation", 14);
		_list.CustomMinimumSize = new Vector2(640, 0);
		scroll.AddChild(_list);
	}

	public void Toggle()
	{
		_open = !_open;
		if (_open)
		{
			Rebuild();
			Visible = true;
			Modulate = new Color(1f, 1f, 1f, 0f);
			var t = CreateTween();
			t.TweenProperty(this, "modulate:a", 1f, 0.22f);
		}
		else
		{
			var t = CreateTween();
			t.TweenProperty(this, "modulate:a", 0f, 0.18f);
			t.TweenCallback(Callable.From(() => Visible = false));
		}
	}

	private void Rebuild()
	{
		foreach (var child in _list.GetChildren())
		{
			child.QueueFree();
		}

		var dir = DiscoveryDirector.Instance;
		if (dir == null)
		{
			return;
		}

		_counter.Text = $"{dir.FoundCount} of {dir.Spots.Count} found";

		var lastDistrict = string.Empty;
		foreach (var spot in dir.Spots)
		{
			if (spot.District != lastDistrict)
			{
				lastDistrict = spot.District;
				var header = GameHud.MakeLabel(spot.District.ToUpperInvariant(), 12, new Color(0.78f, 0.72f, 0.66f, 0.65f));
				_list.AddChild(header);
			}

			var entry = new VBoxContainer();
			entry.AddThemeConstantOverride("separation", 3);

			if (spot.Found)
			{
				entry.AddChild(GameHud.MakeLabel(spot.Name, 19, new Color(0.97f, 0.92f, 0.90f)));
				var note = GameHud.MakeLabel(spot.Note, 14, new Color(0.84f, 0.82f, 0.84f, 0.72f));
				note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
				note.CustomMinimumSize = new Vector2(620, 0);
				entry.AddChild(note);
			}
			else
			{
				entry.AddChild(GameHud.MakeLabel("— — — — —", 19, new Color(0.6f, 0.58f, 0.6f, 0.35f)));
			}

			_list.AddChild(entry);
		}
	}
}
