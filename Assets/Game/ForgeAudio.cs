using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Short generated cues and a looping furnace tone, authored in PCM.</summary>
public sealed class ForgeAudio : MonoBehaviour
{
    private const int Rate = 22050;
    private readonly Dictionary<string,AudioClip> clips = new();
    private readonly System.Random noise = new System.Random(642);
    private AudioSource effects;
    private AudioClip furnace, sampledImpact;
    private float nextHit;

    public void Init(bool assetSample)
    {
        effects = gameObject.AddComponent<AudioSource>();
        effects.playOnAwake = false;
        effects.volume = .4f;
        Sound("slash",.17f,690,160,.68f);
        Sound("leap",.34f,230,62,.36f);
        Sound("wave",.32f,720,260,.24f);
        Sound("spin",.39f,340,580,.47f);
        Sound("parry",.40f,1090,960,.04f);
        Sound("hit",.13f,142,70,.57f);
        Sound("press-impact",.24f,126,42,.67f);
        Sound("shadow-shift",.13f,910,235,.32f);
        if (assetSample)
        {
            sampledImpact = Resources.Load<AudioClip>(ForgeArtActor.Folder + "AnvilImpact");
            if (!sampledImpact) Debug.LogError("ART missing sampled impact audio");
        }
        Sound("hurt",.26f,172,58,.23f);
        Chord("win",new[]{392f,494f,587f,784f});
        Chord("lose",new[]{294f,247f,196f});
        var ambience = gameObject.AddComponent<AudioSource>();
        ambience.playOnAwake = false;
        ambience.loop = true;
        ambience.volume = .08f;
        var bed = new float[Rate*3];
        for (int i=0;i<bed.Length;i++)
        {
            float t=(float)i/Rate;
            bed[i]=(.4f*Mathf.Sin(t*2*Mathf.PI*55)+.15f*Mathf.Sin(t*2*Mathf.PI*110))*(.72f+.18f*Mathf.Cos(2*Mathf.PI*t/3));
        }
        furnace=Clip("Furnace resonance",bed);
        ambience.clip=furnace;
        ambience.Play();
    }

    private void Sound(string id,float duration,float start,float end,float breath)
    {
        var data = new float[Mathf.RoundToInt(duration*Rate)];
        float phase=0f, smoothNoise=0f;
        for (int i=0;i<data.Length;i++)
        {
            float u=(float)i/data.Length;
            phase+=2*Mathf.PI*Mathf.Lerp(start,end,u)/Rate;
            smoothNoise=Mathf.Lerp(smoothNoise, (float)(noise.NextDouble()*2-1),.35f);
            float ring = .55f*Mathf.Sin(phase)+.18f*Mathf.Sin(phase*2.73f);
            float fade = Mathf.Min(i/(.005f*Rate),1)*Mathf.Min((data.Length-i-1)/(.008f*Rate),1);
            data[i]=Mathf.Lerp(ring,smoothNoise,breath)*Mathf.Exp(-3.4f*u)*fade;
        }
        clips[id]=Clip(id,data);
    }

    private void Chord(string id,float[] notes)
    {
        float step=.13f, tail=.44f;
        var data=new float[Mathf.CeilToInt(((notes.Length-1)*step+tail)*Rate)];
        for (int j=0;j<notes.Length;j++)
        {
            int first=Mathf.RoundToInt(j*step*Rate);
            for (int n=0; n<Mathf.RoundToInt(tail*Rate) && first+n<data.Length;n++)
            {
                float t=(float)n/Rate;
                float fade=Mathf.Clamp01(t/.006f)*Mathf.Clamp01((tail-t)/.018f)*Mathf.Exp(-6*t);
                data[first+n]+=.33f*fade*Mathf.Sin(2*Mathf.PI*notes[j]*t);
            }
        }
        clips[id]=Clip(id,data);
    }

    private static AudioClip Clip(string name,float[] data)
    {
        var clip=AudioClip.Create(name,data.Length,1,Rate,false);
        clip.SetData(data,0);
        return clip;
    }

    public void Cue(string id)
    {
        if (string.IsNullOrEmpty(id) || !clips.TryGetValue(id,out var clip)) return;
        if (id=="hit")
        {
            if (Time.unscaledTime<nextHit) return;
            nextHit=Time.unscaledTime+.045f;
        }
        effects.PlayOneShot(id == "press-impact" && sampledImpact ? sampledImpact : clip);
    }

    private void OnDestroy()
    {
        foreach (var clip in clips.Values) if (clip) Destroy(clip);
        if (furnace) Destroy(furnace);
    }
}
