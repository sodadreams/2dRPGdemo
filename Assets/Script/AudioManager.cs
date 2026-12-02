using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 音频总管：全场景只有这一个，别人通过静态方法喊它播声音。
///
/// 为什么需要它：<see cref="AudioDataBaseSO"/> 只是"存货清单"（哪个名字配哪些 clip、音量多少），
/// SO 自己不会出声 —— 必须有 AudioSource 去播。所以清单归 SO，播放归这里。
///
/// 场景里怎么摆：
///   1. 新建一个空物体，改名 [Audio]
///   2. 挂上这个脚本
///   3. 把音频数据 SO 拖进 Data Base 槽
///
/// 用法（别的地方一行就行）：
///   AudioManager.PlayPlayer("domain");     // 玩家音效，自带随机音高
///   AudioManager.PlayUI("click");
///   AudioManager.PlayBGM("battle", loop: true);
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager instance;

    [Header("音频数据（Assets 里右键 → 创建 → 音频设置 → 音频数据）")]
    public AudioDataBaseSO dataBase;

    [Header("同时能叠几个音效声部（连击时前后会被切开的问题靠它解决）")]
    [SerializeField, Range(1, 16)] private int voiceCount = 6;

    [Header("BGM 总音量（会再乘上 SO 里那一条的 volume）")]
    [SerializeField, Range(0f, 1f)] private float bgmVolume = 0.35f;

    [Header("全局 BGM（一进场景就播，留空 = 不自动播）")]
    [Tooltip("填 music 列表里那一条的 audioName")]
    [SerializeField] private string startBgmName = "";

    [Tooltip("勾上 = 循环；不勾 = 播完一遍就停")]
    [SerializeField] private bool loopStartBgm = true;

    /// <summary>音效声部池：轮着用，避免一个 AudioSource 被下一刀打断上一刀</summary>
    private AudioSource[] voices;
    private int nextVoice;

    private AudioSource uiSource;
    private AudioSource bgmSource;

    private static bool warnedMissing;
    private static bool warnedNoDataBase;

    private void Awake()
    {
        // 场景重载（死亡重开）会再建一个，旧的让位，避免两个总管抢着播
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;

        voices = new AudioSource[Mathf.Max(1, voiceCount)];
        for (int i = 0; i < voices.Length; i++)
            voices[i] = CreateSource("SFX_" + i);

        uiSource = CreateSource("UI");
        bgmSource = CreateSource("BGM");
        bgmSource.loop = true;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Start()
    {
        // 全局 BGM：进场景就播，不用任何地方去"启动"它
        // 场景重载（死亡重开）会重新开始播 
        // 以后做多场景不断曲，再给这个物体加 DontDestroyOnLoad
        if (!string.IsNullOrEmpty(startBgmName))
            PlayBGM(startBgmName, loopStartBgm);
    }

    private AudioSource CreateSource(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);

        AudioSource src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;      // 0 = 纯 2D。设成 1 会因为"物体在摄像机侧面"而突然变小声
        return src;
    }

    // ==================== 对外接口 ====================

    /// <summary>玩家音效（挥砍、命中、跳跃、技能…）。pitchVariation 让同一段音每次听感略有不同。</summary>
    public static void PlayPlayer(string audioName, float volumeScale = 1f, float pitchVariation = 0.06f)
    {
        if (instance == null)
        {
            WarnMissing();
            return;
        }

        instance.PlayFromList(
            instance.dataBase != null ? instance.dataBase.player : null,
            audioName, volumeScale, pitchVariation, instance.NextVoice());
    }

    /// <summary>UI 音效（点按钮、开关面板）。固定音高，走单独的声部，不会和战斗音效抢。</summary>
    public static void PlayUI(string audioName, float volumeScale = 1f)
    {
        if (instance == null)
        {
            WarnMissing();
            return;
        }

        instance.PlayFromList(
            instance.dataBase != null ? instance.dataBase.uiAudio : null,
            audioName, volumeScale, 0f, instance.uiSource);
    }

    /// <summary>
    /// 播 BGM。
    /// 注意：BGM 必须走这个（单个 AudioSource + loop），
    /// 用 PlayOneShot 播音乐会因为"同一段音频不能同时播两次"而互相掐断。
    /// </summary>
    public static void PlayBGM(string audioName, bool loop = true)
    {
        if (instance == null)
        {
            WarnMissing();
            return;
        }

        List<AudioData> musicList = instance.dataBase != null ? instance.dataBase.music : null;

        AudioData data = Find(musicList, audioName, quiet: true);
        if (data == null)
        {
            // 老习惯把 BGM 塞进 player 也能用，但会提醒你挪过去
            data = Find(instance.dataBase != null ? instance.dataBase.player : null, audioName, quiet: true);

            if (data != null)
                Debug.LogWarning($"[音频] BGM \"{audioName}\" 现在放在 player 列表里，" +
                                 "建议挪到 music 列表 —— 以后做音量设置时要按组分");
            else
                Debug.LogError($"[音频] BGM \"{audioName}\" 在 music 和 player 里都找不到");
        }

        if (data == null) return;

        AudioClip clip = PickClip(data);
        if (clip == null) return;

        AudioSource src = instance.bgmSource;
        src.clip = clip;
        src.loop = loop;
        src.pitch = 1f;
        src.volume = Mathf.Clamp01(data.volume * instance.bgmVolume);
        src.Play();
    }

    public static void StopBGM()
    {
        if (instance != null && instance.bgmSource != null)
            instance.bgmSource.Stop();
    }

    // ==================== 内部 ====================

    private AudioSource NextVoice()
    {
        nextVoice = (nextVoice + 1) % voices.Length;
        return voices[nextVoice];
    }

    private void PlayFromList(List<AudioData> list, string audioName,
                              float volumeScale, float pitchVariation, AudioSource source)
    {
        if (source == null) return;

        AudioData data = Find(list, audioName);
        if (data == null) return;

        AudioClip clip = PickClip(data);
        if (clip == null) return;

        // 音高必须在这里改：同一个 AudioSource 改 pitch 会影响它正在播的所有声音，
        // 所以"随机音高"和"多声部轮询"必须一起用，不能省。
        source.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        source.PlayOneShot(clip, Mathf.Clamp01(data.volume * volumeScale));
    }

    private static AudioData Find(List<AudioData> list, string audioName, bool quiet = false)
    {
        if (instance != null && instance.dataBase == null && !warnedNoDataBase)
        {
            warnedNoDataBase = true;
            Debug.LogWarning("[音频] AudioManager 上的 Data Base 是空的，声音一个都播不出来", instance);
            return null;
        }

        if (list == null) return null;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && list[i].audioName == audioName)
                return list[i];
        }

        if (quiet) return null;

        // 静默失败是最难查的 bug，所以这里把"现有的名字"全打出来
        List<string> names = new List<string>();
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null) names.Add("\"" + list[i].audioName + "\"");

        Debug.LogError($"[音频] 找不到叫 \"{audioName}\" 的那条。" +
                       $"现在列表里有：{(names.Count > 0 ? string.Join("、", names) : "（空）")}");
        return null;
    }

    private static AudioClip PickClip(AudioData data)
    {
        if (data.clips == null || data.clips.Count == 0)
        {
            Debug.LogWarning($"[音频] \"{data.audioName}\" 这条下面一个 clip 都没有");
            return null;
        }

        // 一条配多个 clip 就随机挑一个，听感不会重复得发腻
        for (int i = 0; i < data.clips.Count; i++)
        {
            AudioClip clip = data.clips[Random.Range(0, data.clips.Count)];
            if (clip != null) return clip;
        }

        return null;
    }

    private static void WarnMissing()
    {
        if (warnedMissing) return;
        warnedMissing = true;
        Debug.LogWarning("[音频] 场景里没有 AudioManager：新建空物体 → 挂 AudioManager → 拖入音频数据 SO");
    }
}
