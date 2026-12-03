using UnityEngine;

public sealed class RoundResultArtwork : ScriptableObject
{
    [SerializeField] private Texture2D[] blueTeam;
    [SerializeField] private Texture2D[] redTeam;

    public Texture2D PickForTeam(int team)
    {
        Texture2D[] choices = team == 0 ? blueTeam : redTeam;
        return choices != null && choices.Length > 0 ? choices[Random.Range(0, choices.Length)] : null;
    }
}
