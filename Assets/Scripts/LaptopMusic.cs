// LaptopMusic.cs
// The song playing from my laptop on the desk ("Cheer Me On" by Malcolm Todd), with music notes
// drifting up out of the laptop while it plays.
//
// Set up by  Bilbao > Add Laptop From Photo  (BlockoutBuilder.cs): it puts this on "Laptop_Music"
// with an AudioSource and the notes' ParticleSystem. The song itself is any audio file in
// Assets/Audio with "cheer" in its name (e.g. Assets/Audio/CheerMeOn.mp3). No file = no music, no notes.
//
// The sound comes from the laptop (3D audio), so it gets louder as you walk up to the desk.
// Press M to pause / play. In the browser, sound starts after the first click or tap
// (browsers don't allow pages to play sound before that).

using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class LaptopMusic : MonoBehaviour
{
    public AudioSource source;
    public ParticleSystem notes;

    bool pausedByPlayer;

    void Start()
    {
        if (source != null && source.clip != null) source.Play();
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) Toggle();
#endif
        // Notes only while the song is actually playing.
        if (notes != null)
        {
            var emission = notes.emission;
            emission.enabled = source != null && source.isPlaying;
        }
    }

    public void Toggle()
    {
        if (source == null || source.clip == null) return;
        if (source.isPlaying) { source.Pause(); pausedByPlayer = true; }
        else if (pausedByPlayer) { source.UnPause(); pausedByPlayer = false; }
        else source.Play();
    }
}
