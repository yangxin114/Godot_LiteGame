using Godot;
using System;

public partial class Crossing
{
    readonly AudioStreamPlayer[] cues=new AudioStreamPlayer[12];
    readonly double[] lastCue=new double[12];
    readonly double[] nextSoundAt=new double[8];
    double duckUntil;
    float duck;
    void InitCues(){
        warningSound=new AudioStreamPlayer2D{Stream=GD.Load<AudioStream>("res://Chapter/steel.wav"),MaxDistance=2100,PanningStrength=1.4f};
        AddChild(warningSound);
        string[] files={"ignite","steel","jade","jade","arrival","steel","jade","firebolt","firefan","whirl","swift","vital"};
        for(int i=0;i<files.Length;i++){
            cues[i]=new AudioStreamPlayer{Stream=GD.Load<AudioStream>("res://Chapter/"+files[i]+".wav"),MaxPolyphony=i==4?1:3};
            AddChild(cues[i]);
        }
    }
    // Cast, weapon, pickup, UI, transition, contact and kill have separate playback budgets.
    void Cue(int id,float pitch=1,float gain=0){
        if(testing || muted || (id==4?opt.music:opt.sfx)==0 || clock<lastCue[id])return;
        var audio=cues[id];
        lastCue[id]=clock+(id==6?.16:id==2?.085:id==5?.065:.025);
        audio.PitchScale=pitch;
        audio.VolumeDb=(id==4?-9:-4)+gain+Mathf.LinearToDb(Math.Max(.0001f,(id==4?opt.music:opt.sfx)/100f));
        audio.Play();
        if(id==4)duckUntil=clock+1.8;
        else if(id==0||id==1||id>=7)duckUntil=Math.Max(duckUntil,clock+(id>=7?.42:.22));
    }
    void Silence(){
        muted=!muted;
        music.StreamPaused=bed.StreamPaused=muted;
        if(muted){warningSound.Stop();foreach(var v in voices)v.Stop();foreach(var v in cues)v.Stop();}
    }
    void PhaseCue(float pitch,bool bright=false){
        Cue(4,pitch);
        if(bright)Cue(3,1.32f,-3);
    }
    double nextDenied;
    void Denied(string reason){
        if(testing || clock<nextDenied)return;
        nextDenied=clock+.45;
        Flash(a.p+Vector2.Up*18,0,Gold,reason);
        Cue(3,.59f,-12);
    }
    void CastCue(string skill){
        Cue(config.Skills.TryGetValue(skill,out var cast)?cast.Cue:0);
    }
}
