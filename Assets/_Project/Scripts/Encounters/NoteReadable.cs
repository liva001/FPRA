using FfhfGame.Player;
using FfhfGame.UI;
using UnityEngine;

namespace FfhfGame.Encounters
{
    /// <summary>Catatan yang bisa dibaca (isi ruang opsional E5). Bukan instrumen psikologis.</summary>
    public class NoteReadable : MonoBehaviour, IInteractable
    {
        [TextArea(3, 8)]
        public string noteText = "Catatan operator: jangan menulis nama partisipan di mana pun.";

        public string PromptText => "Baca catatan (E)";

        public void Interact(Interaction source)
        {
            HudUI.ShowToast(noteText, 7f);
        }
    }
}
