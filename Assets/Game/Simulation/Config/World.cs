using System;
using UnityEngine;

[Serializable]
public struct World {
    public float ground;
    [HideInInspector] public GameObject groundObject;
}