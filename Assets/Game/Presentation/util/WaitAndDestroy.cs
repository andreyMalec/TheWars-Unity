using System;
using UnityEngine;

public class WaitAndDestroy : MonoBehaviour {
    public void Wait(float waitTime) {
        Destroy(gameObject, waitTime);
    }
}