using Godot;
using SmolProject.Player;

namespace SmolProject.Interaction;

public partial class VendingInteractable : StaticBody3D, IInteractable
{
	[Export] public string Prompt { get; set; } = "Buy drink";
	[Export] public string ItemName { get; set; } = "Ramune";
	[Export] public Node3D? ButtonMesh { get; set; }

	private bool _busy;
	private MeshInstance3D? _panel;
	private float _baseEmission = 2.2f;

	public override void _Ready()
	{
		CollisionLayer = 2;
		CollisionMask = 0;
		_panel = FindMesh(this);
		if (_panel?.MaterialOverride is StandardMaterial3D mat && mat.EmissionEnabled)
		{
			_baseEmission = mat.EmissionEnergyMultiplier;
		}
	}

	public bool CanInteract(PlayerContext ctx) => !_busy;

	public void OnFocusEnter(PlayerContext ctx) => SetHighlighted(true);

	public void OnFocusExit(PlayerContext ctx) => SetHighlighted(false);

	public void Interact(PlayerContext ctx)
	{
		if (_busy)
		{
			return;
		}

		_busy = true;
		var target = ButtonMesh ?? _panel;
		if (target != null)
		{
			var tween = CreateTween();
			var original = target.Position;
			tween.TweenProperty(target, "position", original + new Vector3(0f, 0f, 0.02f), 0.08f);
			tween.TweenProperty(target, "position", original, 0.12f);
		}

		GD.Print($"Vending: dispensed {ItemName}");
		GetTree().CreateTimer(0.35).Timeout += () => _busy = false;
	}

	private void SetHighlighted(bool on)
	{
		if (_panel?.MaterialOverride is StandardMaterial3D mat)
		{
			mat.EmissionEnergyMultiplier = on ? _baseEmission * 1.45f : _baseEmission;
		}
	}

	private static MeshInstance3D? FindMesh(Node node)
	{
		MeshInstance3D? fallback = null;
		foreach (var child in node.GetChildren())
		{
			if (child is MeshInstance3D mesh)
			{
				if (mesh.Name == "Panel" || mesh.HasMeta("vending_panel"))
				{
					return mesh;
				}

				fallback ??= mesh;
			}

			var nested = FindMesh(child);
			if (nested != null && (nested.Name == "Panel" || nested.HasMeta("vending_panel")))
			{
				return nested;
			}

			fallback ??= nested;
		}

		return fallback;
	}
}
