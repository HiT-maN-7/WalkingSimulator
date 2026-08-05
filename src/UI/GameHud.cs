using System.Collections.Generic;
using Godot;

namespace SmolProject.UI;

/// <summary>
/// The one on-screen layer: interaction prompt, discovery toasts, the clock,
/// a vignette, and the controls card. Everything is drawn in code so there are
/// no theme assets to keep in sync, and everything fades rather than popping.
/// </summary>
public partial class GameHud : Control
{
	public static GameHud? Instance { get; private set; }

	private Label _clock = null!;
	private Label _place = null!;
	private VBoxContainer _toasts = null!;
	private Control _vignette = null!;
	private PanelContainer _helpCard = null!;
	private Label _inspectTitle = null!;
	private Label _inspectBody = null!;
	private Control _inspectPanel = null!;
	private ColorRect _fade = null!;

	private static readonly Color Ink = new(0.96f, 0.94f, 0.92f);
	private static readonly Color InkDim = new(0.86f, 0.84f, 0.86f, 0.75f);

	public override void _Ready()
	{
		Instance = this;
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsPreset(LayoutPreset.FullRect);

		_vignette = new VignetteRect { MouseFilter = MouseFilterEnum.Ignore };
		_vignette.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(_vignette);

		// ---- clock + place, top left ------------------------------------
		var topLeft = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		topLeft.SetAnchorsAndOffsetsPreset(LayoutPreset.TopLeft, LayoutPresetMode.KeepSize);
		topLeft.OffsetLeft = 34f;
		topLeft.OffsetTop = 26f;
		topLeft.OffsetRight = 420f;
		topLeft.OffsetBottom = 110f;
		topLeft.AddThemeConstantOverride("separation", 2);
		AddChild(topLeft);

		_clock = MakeLabel("18:10", 30, Ink);
		_clock.CustomMinimumSize = new Vector2(0, 38);
		_clock.Modulate = new Color(1f, 1f, 1f, 0.8f);
		topLeft.AddChild(_clock);

		_place = MakeLabel("", 15, InkDim);
		topLeft.AddChild(_place);

		// ---- discovery toasts, bottom left ------------------------------
		_toasts = new VBoxContainer
		{
			MouseFilter = MouseFilterEnum.Ignore,
			Alignment = BoxContainer.AlignmentMode.End
		};
		// Anchor to the bottom-left corner and grow upward from there.
		_toasts.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomLeft, LayoutPresetMode.KeepSize);
		_toasts.AnchorTop = 1f;
		_toasts.AnchorBottom = 1f;
		_toasts.OffsetLeft = 34f;
		_toasts.OffsetRight = 520f;
		_toasts.OffsetTop = -300f;
		_toasts.OffsetBottom = -48f;
		_toasts.GrowVertical = GrowDirection.Begin;
		_toasts.AddThemeConstantOverride("separation", 8);
		AddChild(_toasts);

		// ---- inspect panel ----------------------------------------------
		_inspectPanel = BuildInspectPanel();
		AddChild(_inspectPanel);

		// ---- help card ---------------------------------------------------
		_helpCard = BuildHelpCard();
		AddChild(_helpCard);

		// ---- fade ----------------------------------------------------------
		_fade = new ColorRect { Color = new Color(0f, 0f, 0f, 1f), MouseFilter = MouseFilterEnum.Ignore };
		_fade.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(_fade);
		var open = CreateTween();
		open.TweenInterval(0.35);
		open.TweenProperty(_fade, "color:a", 0f, 1.6f).SetTrans(Tween.TransitionType.Sine);
	}

	public override void _ExitTree()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	public override void _Process(double delta)
	{
		var tod = World.TimeOfDay.Instance;
		if (tod != null)
		{
			var h = Mathf.FloorToInt(tod.Hour);
			var m = Mathf.FloorToInt((tod.Hour - h) * 60f);
			_clock.Text = $"{h:00}:{m:00}";
		}
	}

	/// <summary>Sets the small district caption under the clock.</summary>
	public void SetPlace(string place)
	{
		if (_place.Text == place)
		{
			return;
		}

		_place.Text = place;
		_place.Modulate = new Color(1f, 1f, 1f, 0f);
		var t = CreateTween();
		t.TweenProperty(_place, "modulate:a", 0.75f, 0.8f);
	}

	/// <summary>Slide-in notification, used for discoveries and small events.</summary>
	public void Toast(string headline, string detail = "")
	{
		var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		var line = MakeLabel(headline, 19, Ink);
		box.AddChild(line);
		if (!string.IsNullOrEmpty(detail))
		{
			box.AddChild(MakeLabel(detail, 14, InkDim));
		}

		box.Modulate = new Color(1f, 1f, 1f, 0f);
		box.Position = new Vector2(-24f, 0f);
		_toasts.AddChild(box);

		var t = CreateTween();
		t.TweenProperty(box, "modulate:a", 1f, 0.45f).SetTrans(Tween.TransitionType.Sine);
		t.Parallel().TweenProperty(box, "position:x", 0f, 0.5f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		t.TweenInterval(4.5);
		t.TweenProperty(box, "modulate:a", 0f, 1.1f);
		t.TweenCallback(Callable.From(box.QueueFree));
	}

	public void ShowInspect(string title, string body)
	{
		_inspectTitle.Text = title;
		_inspectBody.Text = body;
		_inspectPanel.Visible = true;
		_inspectPanel.Modulate = new Color(1f, 1f, 1f, 0f);
		var t = CreateTween();
		t.TweenProperty(_inspectPanel, "modulate:a", 1f, 0.35f);
	}

	public void HideInspect()
	{
		if (!_inspectPanel.Visible)
		{
			return;
		}

		var t = CreateTween();
		t.TweenProperty(_inspectPanel, "modulate:a", 0f, 0.25f);
		t.TweenCallback(Callable.From(() => _inspectPanel.Visible = false));
	}

	public void ToggleHelp()
	{
		_helpCard.Visible = !_helpCard.Visible;
	}

	public void SetHudVisible(bool visible)
	{
		foreach (var child in GetChildren())
		{
			if (child is CanvasItem ci && ci != _fade)
			{
				ci.Visible = visible && (ci != _helpCard || _helpCard.Visible);
			}
		}
	}

	private Control BuildInspectPanel()
	{
		var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
		panel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterBottom, LayoutPresetMode.KeepSize);
		panel.CustomMinimumSize = new Vector2(660, 0);
		panel.OffsetLeft = -330f;
		panel.OffsetRight = 330f;
		panel.OffsetTop = -300f;
		panel.OffsetBottom = -110f;
		panel.AddThemeStyleboxOverride("panel", Card());

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 26);
		margin.AddThemeConstantOverride("margin_right", 26);
		margin.AddThemeConstantOverride("margin_top", 18);
		margin.AddThemeConstantOverride("margin_bottom", 20);
		panel.AddChild(margin);

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 8);
		margin.AddChild(box);

		_inspectTitle = MakeLabel("", 22, Ink);
		box.AddChild(_inspectTitle);
		_inspectBody = MakeLabel("", 15, InkDim);
		_inspectBody.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		_inspectBody.CustomMinimumSize = new Vector2(600, 0);
		box.AddChild(_inspectBody);
		box.AddChild(MakeLabel("E — step back", 13, new Color(0.8f, 0.78f, 0.8f, 0.5f)));
		return panel;
	}

	private PanelContainer BuildHelpCard()
	{
		var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
		panel.SetAnchorsAndOffsetsPreset(LayoutPreset.CenterRight, LayoutPresetMode.KeepSize);
		panel.OffsetLeft = -360f;
		panel.OffsetRight = -34f;
		panel.OffsetTop = -130f;
		panel.OffsetBottom = 130f;
		panel.AddThemeStyleboxOverride("panel", Card());

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 24);
		margin.AddThemeConstantOverride("margin_right", 24);
		margin.AddThemeConstantOverride("margin_top", 18);
		margin.AddThemeConstantOverride("margin_bottom", 18);
		panel.AddChild(margin);

		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 5);
		margin.AddChild(box);
		box.AddChild(MakeLabel("Controls", 19, Ink));
		foreach (var line in new[]
		{
			"WASD — walk        Shift — sprint",
			"Space — jump       E — interact",
			"Mouse — look       F — photo mode",
			"J — journal        1-5 — time presets",
			"[ ] — nudge time   P — pause time",
			"H — this card      Esc — free cursor"
		})
		{
			box.AddChild(MakeLabel(line, 14, InkDim));
		}

		return panel;
	}

	internal static StyleBoxFlat Card()
	{
		return new StyleBoxFlat
		{
			BgColor = new Color(0.06f, 0.06f, 0.08f, 0.72f),
			BorderColor = new Color(1f, 1f, 1f, 0.10f),
			BorderWidthTop = 1,
			BorderWidthBottom = 1,
			BorderWidthLeft = 1,
			BorderWidthRight = 1,
			CornerRadiusTopLeft = 6,
			CornerRadiusTopRight = 6,
			CornerRadiusBottomLeft = 6,
			CornerRadiusBottomRight = 6
		};
	}

	internal static Label MakeLabel(string text, int size, Color color)
	{
		var l = new Label
		{
			Text = text,
			MouseFilter = MouseFilterEnum.Ignore
		};
		l.AddThemeFontSizeOverride("font_size", size);
		l.AddThemeColorOverride("font_color", color);
		// A soft shadow keeps text readable against a bright sky.
		l.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.55f));
		l.AddThemeConstantOverride("shadow_offset_x", 0);
		l.AddThemeConstantOverride("shadow_offset_y", 1);
		l.AddThemeConstantOverride("shadow_outline_size", 3);
		return l;
	}
}

/// <summary>Corner darkening drawn in a shader so it costs nothing to move.</summary>
public partial class VignetteRect : Control
{
	private ColorRect _rect = null!;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		var shader = new Shader
		{
			Code = """
				shader_type canvas_item;
				uniform float strength : hint_range(0.0, 1.0) = 0.38;
				uniform float softness : hint_range(0.1, 2.0) = 0.85;
				void fragment() {
					vec2 d = (UV - 0.5) * vec2(1.0, 0.72);
					float v = smoothstep(0.30, softness, length(d));
					COLOR = vec4(0.02, 0.02, 0.04, v * strength);
				}
				"""
		};

		_rect = new ColorRect { Material = new ShaderMaterial { Shader = shader }, MouseFilter = MouseFilterEnum.Ignore };
		_rect.SetAnchorsPreset(LayoutPreset.FullRect);
		AddChild(_rect);
	}
}
