using System;
using UnityEngine;

// One authored line; portrait is optional for narration or characters without artwork.
[Serializable]
public class DialogueEntry
{
    [SerializeField] private string speaker;
    [TextArea(2, 5)] [SerializeField] private string text;
    [SerializeField] private Sprite portrait;

    public string Speaker => speaker;
    public string Text => text;
    public Sprite Portrait => portrait;

    public DialogueSystem.DialogueLine ToDialogueLine()
    {
        return new DialogueSystem.DialogueLine(speaker, text, portrait);
    }
}

[CreateAssetMenu(menuName = "Parallax/Dialogue Sequence")]
public class DialogueSequence : ScriptableObject
{
    [SerializeField] private DialogueEntry[] entries;
    public DialogueEntry[] Entries => entries ?? Array.Empty<DialogueEntry>();

    public DialogueSystem.DialogueLine[] ToDialogueLines()
    {
        // Convert authored entries to the runtime format and keep empty slots safe to display.
        DialogueSystem.DialogueLine[] result = new DialogueSystem.DialogueLine[Entries.Length];
        for (int i = 0; i < result.Length; i++)
            result[i] = Entries[i] != null ? Entries[i].ToDialogueLine() : new DialogueSystem.DialogueLine(string.Empty, string.Empty);
        return result;
    }
}
