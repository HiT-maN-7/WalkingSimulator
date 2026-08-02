using SmolProject.Player;

namespace SmolProject.Interaction;

public interface IInteractable
{
	string Prompt { get; }
	bool CanInteract(PlayerContext ctx);
	void OnFocusEnter(PlayerContext ctx);
	void OnFocusExit(PlayerContext ctx);
	void Interact(PlayerContext ctx);
}
