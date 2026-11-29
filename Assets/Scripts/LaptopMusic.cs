// LaptopMusic.cs
// The song playing from my laptop on the desk ("Cheer Me On" by Malcolm Todd), with music notes
// drifting up out of the laptop while it plays.
//
// Set up by  Bilbao > Add Laptop From Photo  (BlockoutBuilder.cs): it puts this on "Laptop_Music"
// with an AudioSource and the notes' ParticleSystem. The song itself is any audio file in
// Assets/Audio with "cheer" in its name (e.g. Assets/Audio/CheerMeOn.ogg). No file = no music, no notes.
//
// The sound comes from the laptop (3D audio), so it gets louder as you walk up to the desk.
// Walk up to the laptop and press E (or tap on a phone) to pause / play: the prompt comes from
// Interactable + InteractPrompts. In the browser, sound starts after the first click or tap
// (browsers don't allow pages to play sound before that).

using UnityEngine;

public class LaptopMusic : MonoBehaviour
{
    public AudioSource source;
    public ParticleSystem notes;

    Interactable prompt;
    bool pausedByPlayer;

    void Awake()
    {
        // (added here so laptops set up before the E prompt existed get one too)
        prompt = GetComponent<Interactable>();
        if (prompt == null) prompt = gameObject.AddComponent<Interactable>();
        prompt.promptOffset = new Vector3(0f, 0.22f, 0f);   // just above the laptop screen
        prompt.onInteract.AddListener(Toggle);
    }

    void Start()
    {
        if (source != null && source.clip != null) source.Play();
        else prompt.enabled = false;   // no song in the project: nothing to interact with
    }

    void Update()
    {
        bool playing = source != null && source.isPlaying;
        // Notes only while the song is actually playing.
        if (notes != null)
        {
            var emission = notes.emission;
            emission.enabled = playing;
        }
        prompt.label = playing ? "Pause music" : "Play music";
    }

    public void Toggle()
    {
        if (source == null || source.clip == null) return;
        if (source.isPlaying) { source.Pause(); pausedByPlayer = true; }
        else if (pausedByPlayer) { source.UnPause(); pausedByPlayer = false; }
        else source.Play();
    }
}
