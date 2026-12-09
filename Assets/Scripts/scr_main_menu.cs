using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class scr_main_menu : MonoBehaviour
{
    [SerializeField] private Animator fadeInAndOut;
    [SerializeField] private string firstScene;
    [SerializeField] private string dontDestroy;


    public void FadeOut()
    {
        fadeInAndOut.SetBool("fadein", false);

        StartCoroutine(WaitForFade());
    }

    private IEnumerator WaitForFade()
    {
        AsyncOperation asyncLoad = SceneManager.LoadSceneAsync(dontDestroy);

        asyncLoad.allowSceneActivation = false;

        //Wait for screen to go black
        yield return new WaitForSeconds(5f);


        

        asyncLoad.allowSceneActivation = true;


        while ((!asyncLoad.isDone))
        {
            yield return null;
        }
    }
}
