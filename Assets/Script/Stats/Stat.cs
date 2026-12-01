using System;
using UnityEngine;
[Serializable]//可以让类在检查器里序列化
public class Stat
{
    [SerializeField] private float baseValue;


    public float GetValue()
    {
        return baseValue;
    }
}
