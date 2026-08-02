using Godot;

namespace SmolProject.UI;

public enum ReticleState
{
	Hidden,
	Idle,
	Active
}

public partial class ReticleHUD : Control
{
	private ColorRect _dot = null!;
	private ColorRect _ring = null!;
	private Label _prompt = null!;
	private ReticleState _state = ReticleState.Idle;
	private Tween? _tween;

	private static readonly Color IdleColor = new(1f, 1f, 1f, 0.45f);
	private static readonly Color ActiveColor = new(1f, 0.86f, 0.78f, 0.9f);

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		SetAnchorsPreset(LayoutPreset.FullRect);

		_dot = new ColorRect
		{
			Color = IdleColor,
			MouseFilter = MouseFilterEnum.Ignore,
			CustomMinimumSize = new Vector2(4, 4)
		};
		_dot.Size = new Vector2(4, 4);
		AddChild(_dot);

		_ring = new ColorRect
		{
			Color = new Color(1f, 0.86f, 0.78f, 0f),
			MouseFilter = MouseFilterEnum.Ignore,
			CustomMinimumSize = new Vector2(14, 14)
		};
		_ring.Size = new Vector2(14, 14);
		AddChild(_ring);

		_prompt = new Label
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			MouseFilter = MouseFilterEnum.Ignore,
			Modulate = new Color(1f, 1f, 1f, 0f)
		};
		_prompt.AddThemeColorOverride("font_color", new Color(1f, 0.93f, 0.88f));
		_prompt.AddThemeFontSizeOverride("font_size", 18);
		AddChild(_prompt);

		SetState(ReticleState.Idle, string.Empty);
		Resized += CenterElements;
		CenterElements();
	}

	public void SetState(ReticleState state, string prompt)
	{
		_state = state;
		_prompt.Text = prompt;
		_tween?.Kill();
		_tween = CreateTween();

		switch (state)
		{
			case ReticleState.Hidden:
				_tween.TweenProperty(_dot, "color", new Color(1, 1, 1, 0), 0.15f);
				_tween.Parallel().TweenProperty(_ring, "color", new Color(1, 0.86f, 0.78f, 0), 0.15f);
				_tween.Parallel().TweenProperty(_prompt, "modulate:a", 0f, 0.15f);
				break;
			case ReticleState.Idle:
				_tween.TweenProperty(_dot, "color", IdleColor, 0.18f);
				_tween.Parallel().TweenProperty(_ring, "color", new Color(1, 0.86f, 0.78f, 0), 0.18f);
				_tween.Parallel().TweenProperty(_prompt, "modulate:a", 0f, 0.15f);
				break;
			case ReticleState.Active:
				_tween.TweenProperty(_dot, "color", ActiveColor, 0.18f);
				_tween.Parallel().TweenProperty(_ring, "color", new Color(1f, 0.86f, 0.78f, 0.55f), 0.18f);
				_tween.Parallel().TweenProperty(_prompt, "modulate:a", string.IsNullOrEmpty(prompt) ? 0f : 0.95f, 0.2f);
				break;
		}

		CenterElements();
	}

	private void CenterElements()
	{
		var center = Size * 0.5f;
		_dot.Position = center - _dot.Size * 0.5f;
		_ring.Position = center - _ring.Size * 0.5f;
		_prompt.Size = new Vector2(320, 28);
		_prompt.Position = new Vector2(center.X - 160f, center.Y + 18f);
	}
}
