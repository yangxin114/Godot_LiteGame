using Godot;
using System;
using System.Text.Json;

public partial class Crossing
{
    async void CheckMix(){
        var capture = new AudioEffectCapture { BufferLength = .5f };
        int index=AudioServer.GetBusEffectCount(0);
        AudioServer.AddBusEffect(0,capture);
        bool pass=true;
        try{
            if(FileAccess.FileExists(SettingsPath))
                opt=JsonSerializer.Deserialize<Options>(FileAccess.GetFileAsString(SettingsPath),json)??new();
            ApplyOptions(false,false);
            GD.Print($"MIX music={opt.music} sfx={opt.sfx}");
            async System.Threading.Tasks.Task Sample(string name,Action play,bool audible){
                foreach(var v in voices)v.Stop();
                foreach(var v in cues)v.Stop();
                await ToSignal(GetTree().CreateTimer(.1),SceneTreeTimer.SignalName.Timeout);
                capture.ClearBuffer();
                play();
                await ToSignal(GetTree().CreateTimer(.25),SceneTreeTimer.SignalName.Timeout);
                float peak=0;
                var frames=capture.GetBuffer(capture.GetFramesAvailable());
                foreach(var frame in frames)peak=Math.Max(peak,Math.Max(Math.Abs(frame.X),Math.Abs(frame.Y)));
                GD.Print($"MIX {name} frames={frames.Length} peak={Mathf.LinearToDb(peak):F1} dB");
                pass &= frames.Length>0 && (audible?peak>.01f:peak<.0001f);
            }
            await Sample("attack",()=>Sound(0),opt.sfx>0);
            foreach(var cast in config.Skills.Values)
                await Sample(cast.Id,()=>CastCue(cast.Id),opt.sfx>0);
            await Sample("impact",()=>Cue(5,.72f,-3),opt.sfx>0);
            await Sample("pickup",()=>Cue(2,1.42f,-5),opt.sfx>0);
            await Sample("transition",()=>PhaseCue(1),opt.music>0);
            Silence();
            await Sample("muted",()=>CastCue("FireBallSkill"),false);
        }catch(Exception e){GD.PrintErr(e);pass=false;}
        AudioServer.RemoveBusEffect(0,index);
        GD.Print(pass?"MIX PASS":"MIX FAIL");
        GetTree().Quit(pass?0:1);
    }
}
