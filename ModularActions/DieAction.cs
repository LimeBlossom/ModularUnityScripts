using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DieAction : MonoBehaviour, IActivatable
{
    [SerializeField] private GameObject toDie;

    public void Activate()
    {
        GameObject target = toDie != null ? toDie : gameObject;
        // Destroy is deferred to the end of the frame in play mode and refused in edit mode (EditMode tests);
        // DestroyImmediate is the edit-mode equivalent, so a test can see the piece gone at once.
        if (Application.isPlaying)
        {
            Destroy(target);
        }
        else
        {
            DestroyImmediate(target);
        }
    }
}
