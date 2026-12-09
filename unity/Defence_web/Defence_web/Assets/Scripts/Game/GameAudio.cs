using System;
using DefenceWeb.Simulation;
using UnityEngine;

namespace DefenceWeb.Game
{
    /// <summary>Web theme port: one generated 20-second loop and four bounded effect voices. Starts muted.</summary>
    public sealed class GameAudio : IDisposable
    {
        private const int Rate=22050;
        private readonly PresentationSettings _settings;
        private readonly AudioSource _music;
        private readonly AudioSource[] _voices=new AudioSource[4];
        private readonly AudioClip[] _effects=new AudioClip[5];
        private AudioClip _theme;
        private bool _suspended;
        private double _lastCannon=-100;
        public bool Enabled {get;private set;}
        public float Volume {get;private set;}=.35f;
        public GameAudio(Transform parent, PresentationSettings settings = null)
        {
            _settings=settings != null ? settings : ScriptableObject.CreateInstance<PresentationSettings>();
            _music=NewSource(parent,"Kingdom music");_music.loop=true;
            for(int i=0;i<_voices.Length;i++)_voices[i]=NewSource(parent,"Effect voice "+i);
            Volume=Mathf.Clamp01(PlayerPrefs.GetFloat("DefenceWeb.musicVolume",_settings.DefaultMusicVolume));
            Enabled=PlayerPrefs.GetInt("DefenceWeb.sound",0)==1;Sync();
        }
        private static AudioSource NewSource(Transform p,string name){var go=new GameObject(name);go.transform.SetParent(p,false);var s=go.AddComponent<AudioSource>();s.playOnAwake=false;s.spatialBlend=0;return s;}
        public void SetEnabled(bool enabled){Enabled=enabled;PlayerPrefs.SetInt("DefenceWeb.sound",enabled?1:0);PlayerPrefs.Save();Sync();}
        public void SetVolume(float volume){Volume=Mathf.Clamp01(volume);PlayerPrefs.SetFloat("DefenceWeb.musicVolume",Volume);PlayerPrefs.Save();_music.volume=Volume;}
        public void Suspend(bool value){_suspended=value;Sync();}
        private void Sync()
        {
            if(!Enabled||_suspended){_music.Pause();foreach(var v in _voices)v.Stop();return;}
            if(_theme==null){_theme=Theme();_music.clip=_theme;_music.volume=Volume;_music.Play();}else if(!_music.isPlaying)_music.UnPause();
        }
        public void Consume(Kingdom s)
        {
            if(!Enabled||_suspended)return;
            foreach(var e in s.Events){if(e.Type==SimEventType.Shot&&e.Kind==BuildingType.Cannon)Play(0);else if(e.Type==SimEventType.Meteor)Play(1);else if(e.Type==SimEventType.Repair)Play(2);}
        }
        // 0 cannon, 1 meteor, 2 repair, 3 build, 4 victory.
        public void Play(int kind)
        {
            if(!Enabled||_suspended)return;
            if(kind==0&&AudioSettings.dspTime-_lastCannon<_settings.CannonSoundInterval)return;
            AudioSource voice=null;foreach(var v in _voices)if(!v.isPlaying){voice=v;break;}if(voice==null)return;
            if(_effects[kind]==null)_effects[kind]=Effect(kind);voice.clip=_effects[kind];voice.volume=kind==0?_settings.CannonVolume:_settings.EffectVolume;voice.Play();if(kind==0)_lastCannon=AudioSettings.dspTime;
        }
        private static AudioClip Clip(string name,float[] samples){var c=AudioClip.Create(name,samples.Length,1,Rate,false);c.SetData(samples,0);return c;}
        private static AudioClip Effect(int kind)
        {
            float[] samples=new float[(int)(Rate*(kind==0?.27:.32))];double phase=0,noise=0;uint seed=7;
            for(int i=0;i<samples.Length;i++){double t=i/(double)Rate,f=kind==0?145*Math.Pow(38.0/145,t/.22):kind==1?120*Math.Pow(40.0/120,t/.25):kind==2?660:kind==3?440:523*Math.Pow(2,t/.25);phase+=2*Math.PI*f/Rate;seed=unchecked(seed*1664525+1013904223);noise=noise*.8+(seed/2147483648.0-1)*.2;double env=Math.Min(1,t/.008)*Math.Exp(-t*(kind==0?26:15));samples[i]=(float)((Math.Sin(phase)*.2+(kind==0?noise*.45:0))*env);}
            return Clip("Kingdom effect "+kind,samples);
        }
        private static AudioClip Theme()
        {
            const double beat=60.0/96;var samples=new float[Rate*20];
            int[,] chords={{48,52,55},{43,50,55},{45,48,52},{41,48,53},{48,52,55},{43,47,50},{41,45,48},{43,50,55}};
            int[,] melody={{72,76,79,76},{74,71,67,71},{72,76,81,79},{77,76,72,69},{76,79,84,79},{79,74,71,67},{69,72,77,76},{74,71,67,71}};int[] arp={0,1,2,1,0,2,1,2};
            void Note(int midi,double start,double duration,double volume,bool pluck=false){double hz=440*Math.Pow(2,(midi-69)/12.0);int first=(int)Math.Round(start*Rate),count=(int)(duration*Rate);for(int i=0;i<count;i++){double t=i/(double)Rate,p=2*Math.PI*hz*t,env=pluck?Math.Min(1,t/.012)*Math.Exp(-4*t/duration)*(1-t/duration):Math.Pow(Math.Sin(Math.PI*t/duration),2);float v=(float)((Math.Sin(p)+.22*Math.Sin(p*2)+.06*Math.Sin(p*3))*env*volume);int index=(first+i)%samples.Length;samples[index]+=v;samples[(index+(int)Math.Round(.23*Rate))%samples.Length]+=v*.18f;}}
            for(int bar=0;bar<8;bar++){double start=bar*4*beat;for(int j=0;j<3;j++)Note(chords[bar,j],start,4.4*beat,.045);Note(chords[bar,0]-12,start,3.8*beat,.055);for(int step=0;step<8;step++)Note(chords[bar,arp[step]]+12,start+step*.5*beat,beat*.95,.07,true);for(int j=0;j<4;j++)Note(melody[bar,j],start+j*beat,beat*.9,.1);}
            return Clip("Verdant Keep pastoral theme",samples);
        }
        public void Dispose(){if(_theme!=null)UnityEngine.Object.Destroy(_theme);foreach(var c in _effects)if(c!=null)UnityEngine.Object.Destroy(c);}
    }
}
