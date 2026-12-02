using UnityEngine;
using System.Collections.Generic;
[CreateAssetMenu(menuName = "音频设置/音频数据")]
public class AudioDataBaseSO : ScriptableObject
{
    public List<AudioData> player;
    public List<AudioData> uiAudio;

    [Tooltip("BGM / 环境音乐。和 player 分开，因为设置菜单里'音乐音量'和'音效音量'是两个滑条")]
    public List<AudioData> music;

}




[System.Serializable]
public class AudioData
{
    public string audioName;
    public List<AudioClip> clips = new List<AudioClip>();
    [Range(0f, 1f)] public float volume = 1f;
   
}