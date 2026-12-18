using UnityEngine;
using UnityEngine.Playables;

public class TutorialCutscene : MonoBehaviour
{
    public void Play(bool isTutorial)
    {
        if(!isTutorial) return;
        PlayableDirector playableDirector = GetComponent<PlayableDirector>();
        playableDirector.Play();
    }
}
