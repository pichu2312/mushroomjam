using Unity.VectorGraphics;
using UnityEngine;

public class scr_door : MonoBehaviour
{
    [SerializeField] string newScene;
    [SerializeField] public int entranceId;


    void OnTriggerEnter2D(Collider2D collision)
    {
        scr_player other = collision.GetComponent<scr_player>();
        if (other != null)
        {
            if (other.state != scr_player.State.Transition)
            {
                other.BeginTransition(newScene, entranceId);
            }
        }
    }
}
