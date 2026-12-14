using System;
using System.Collections;
using System.IO;
using System.Linq;
using DefenceWeb.Game;
using DefenceWeb.Game.Input;
using DefenceWeb.Game.Rendering;
using DefenceWeb.Persistence;
using DefenceWeb.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace DefenceWeb.Tests
{
    /// <summary>Run with -defence-save-dir pointing at a disposable validation directory.</summary>
    public sealed class RuntimeIntegrationTests
    {
        private KingdomRunner _runner;
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Assert.That(KingdomRunner.ValidationSaveDirectory(),Is.Not.Null,
                "Use -defence-save-dir to isolate tests from player saves.");
            _runner=Object.FindAnyObjectByType<KingdomRunner>();
            if(_runner==null)_runner=new GameObject("Test Kingdom").AddComponent<KingdomRunner>();
            _runner.CancelBenchmark();
            var close=_runner.GetComponentsInChildren<Button>().FirstOrDefault(b=>b.name=="Close");
            if(close!=null)close.onClick.Invoke();
            _runner.SendMessage("OnApplicationFocus",true);
            _runner.SendMessage("OnApplicationPause",false);
            _runner.SkipIntro();_runner.BeginGame();_runner.ResetKingdom();
            _runner.Sim.Auto=false;_runner.Paused=false;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if(_runner!=null){_runner.CancelBenchmark();_runner.SendMessage("OnApplicationFocus",true);_runner.SendMessage("OnApplicationPause",false);}
            yield return null;
        }

        private Button Button(string name) => _runner.GetComponentsInChildren<Button>(true).Single(b=>b.name==name);

        [UnityTest]
        public IEnumerator NewEnemyRolesRenderAndExplainCounters()
        {
            var s=_runner.Sim;s.Wave=9;s.StartWave();_runner.Paused=true;
            for(byte role=1;role<=5;role++)
            {
                int i=s.Free[s.Free.Count-1];Assert.IsTrue(s.Spawn(false,false,false,12,Front.North,role));
                s.Units.X[i]=7+role*2;s.Units.Z[i]=4;
                if(role<=2){s.Units.Cast[i]=.6;s.Units.CastX[i]=s.Units.X[i];s.Units.CastZ[i]=role==2?7:4;}
                if(role==3){s.Units.HealedAt[i]=s.Time;s.Units.HealX[i]=9;s.Units.HealZ[i]=4;}
            }
            var renderer=new EnemyRenderer();renderer.Render(s);Assert.That(renderer.LastCount,Is.EqualTo(5));
            yield return null;yield return null;
            Button("Help").onClick.Invoke();yield return null;
            foreach(string name in new[]{"주술사","돌격 늑대","방패병","슬라임"})
                Assert.That(_runner.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(name)),Is.True);
            Button("Close").onClick.Invoke();LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BossTelegraphsRenderAndHelpNamesEachPattern()
        {
            var fx=new EnemyFx();var renderer=new EnemyRenderer();
            foreach(int wave in new[]{5,10,15,20})
            {
                _runner.ResetKingdom();var s=_runner.Sim;s.Wave=wave;s.StartWave();_runner.Paused=true;
                int i=s.Free[s.Free.Count-1];s.Spawn(true);s.Units.X[i]=12;s.Units.Z[i]=6;s.Units.SpecialCooldown[i]=0;
                s.StartBossAttack(i,12,8);fx.Render(s);renderer.Render(s);yield return null;
                if(wave==20){s.Units.BossStage[i]=1;s.Units.Cast[i]=1;fx.Render(s);yield return null;}
                Button("Help").onClick.Invoke();yield return null;
                Assert.That(_runner.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(GameConfig.BossPatterns[wave/5].Name)),Is.True);
                Button("Close").onClick.Invoke();
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator MenusPauseRestoreAndShowRosterAndSkills()
        {
            Button("Help").onClick.Invoke();yield return null;
            Assert.That(_runner.Paused,Is.True);Assert.That(_runner.Playing,Is.False);
            Assert.That(_runner.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("플레이 방법")),Is.True);
            Button("Close").onClick.Invoke();yield return null;Assert.That(_runner.Playing,Is.True);
            Button("Hero").onClick.Invoke();Button("HeroChange").onClick.Invoke();yield return null;
            foreach(var id in GameConfig.HeroRosterOrder)
                Assert.That(_runner.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(GameConfig.HeroRoster[id].Name)),Is.True);
            Button("Close").onClick.Invoke();Button("HeroFocus").onClick.Invoke();yield return null;
            foreach(var key in _runner.Sim.Hero.Skills)
                Assert.That(_runner.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(_runner.Sim.Hero.Def.Skill(key).Name)),Is.True);
            Button("Close").onClick.Invoke();LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BackgroundAndFocusStopTicksAndSaveWithoutChangingPausePreference()
        {
            _runner.Paused=true;_runner.SendMessage("OnApplicationPause",true);
            double time=_runner.Sim.Time;yield return new WaitForSecondsRealtime(.15f);
            Assert.That(_runner.Sim.Time,Is.EqualTo(time));Assert.That(_runner.Playing,Is.False);
            var storage=new FileStorage(KingdomRunner.ValidationSaveDirectory());
            Assert.That(new SaveStore(()=>storage).Load().Saved,Is.Not.Null);
            _runner.SendMessage("OnApplicationFocus",false);_runner.SendMessage("OnApplicationPause",false);
            Assert.That(_runner.Playing,Is.False);
            _runner.SendMessage("OnApplicationFocus",true);Assert.That(_runner.Paused,Is.True);
            _runner.Paused=false;yield return new WaitForSecondsRealtime(.12f);
            Assert.That(_runner.Sim.Time,Is.GreaterThan(time));LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator ThreeHeroModelsAndAllSkillPosesRemainFinite()
        {
            foreach(var id in GameConfig.HeroRosterOrder)
            {
                _runner.Controller.SelectHero(id);yield return null;
                var h=_runner.Sim.Hero;
                // Presentation fixtures isolate every cast without changing combat rules.
                foreach(var key in h.Skills)
                {
                    var cast=h.SkillCasts[(int)key];cast.At=_runner.Sim.Time;cast.Serial++;
                    cast.X=cast.EndX=h.X;cast.Z=cast.EndZ=h.Z;cast.Facing=h.Facing;
                    h.WTime=key==HeroSkill.W?1:0;h.ETime=key==HeroSkill.E?1:0;h.RTime=key==HeroSkill.R?1:0;
                    yield return new WaitForSecondsRealtime(.12f);
                    var root=_runner.transform.Find("Articulated Hero");Assert.That(root,Is.Not.Null);
                    foreach(var t in root.GetComponentsInChildren<Transform>())
                        Assert.That(float.IsNaN(t.position.sqrMagnitude)||float.IsInfinity(t.position.sqrMagnitude),Is.False,t.name);
                }
                h.WTime=h.ETime=h.RTime=0;
            }
            Assert.That(FxMaterials.Shader,Is.Not.Null);Assert.That(FxMaterials.Shader.isSupported,Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BenchmarkInterruptionRestoresKingdomAndDoesNotSaveFixture()
        {
            var original=_runner.Sim;_runner.Save();
            var storage=new FileStorage(KingdomRunner.ValidationSaveDirectory());
            _runner.StartBenchmark(500);string before=storage.GetItem(SaveStore.SaveKey);yield return null;
            Assert.That(_runner.Sim,Is.Not.SameAs(original));_runner.Save();
            Assert.That(storage.GetItem(SaveStore.SaveKey),Is.EqualTo(before));
            _runner.SendMessage("OnApplicationPause",true);yield return null;
            Assert.That(_runner.ActiveBenchmark,Is.Null);Assert.That(_runner.Sim,Is.SameAs(original));
            _runner.SendMessage("OnApplicationPause",false);LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Sustained50010002000RenderBenchmarks()
        {
            foreach(int target in new[]{500,1000,2000})
            {
                LogAssert.Expect(LogType.Log,new System.Text.RegularExpressions.Regex(@"\[DefenceWeb\] 성능 측정"));
                LogAssert.Expect(LogType.Log,new System.Text.RegularExpressions.Regex(@"\[DefenceWeb\] 측정 파일:"));
                _runner.StartBenchmark(target);float deadline=Time.realtimeSinceStartup+35;
                while(_runner.ActiveBenchmark!=null&&Time.realtimeSinceStartup<deadline)yield return null;
                Assert.That(_runner.ActiveBenchmark,Is.Null,"benchmark timed out");
                Assert.That(_runner.LastBenchmark,Is.Not.Null);
                Assert.That(_runner.LastBenchmark.Target,Is.EqualTo(target));
                Assert.That(_runner.LastBenchmark.Frames,Is.GreaterThan(10));
                Assert.That(_runner.LastBenchmark.ActiveMin,Is.GreaterThanOrEqualTo(target-10));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void FileSaveRoundTripUsesValidatedBackupAndIgnoresOrphanTemp()
        {
            string folder=Path.Combine(KingdomRunner.ValidationSaveDirectory(),"storage-case");
            var storage=new FileStorage(folder);var store=new SaveStore(()=>storage);
            var sim=new Kingdom();store.Reset(()=>sim.Serialize());sim.Resources.Gold=1234;store.Save(()=>sim.Serialize());
            sim.Resources.Gold=5678;store.Save(()=>sim.Serialize());
            Assert.That(new SaveStore(()=>new FileStorage(folder)).Load().Saved.resources.gold,Is.EqualTo(5678));
            File.WriteAllText(Path.Combine(folder,SaveStore.SaveKey+".json.tmp"),"partial");
            storage.SetItem(SaveStore.SaveKey,"broken");
            Assert.That(new SaveStore(()=>storage).Load().Saved.resources.gold,Is.EqualTo(1234));
        }

        [Test]
        public void CancelledGesturesCannotTurnIntoTapAfterResume()
        {
            var gesture=new TouchGesture();gesture.Down(1,Vector2.zero);gesture.Clear();
            Assert.That(gesture.Up(1,Vector2.zero),Is.False);
            gesture.Down(2,Vector2.zero);Assert.That(gesture.Up(2,Vector2.zero),Is.True);
        }

        [UnityTest]
        public IEnumerator AudioUsesBoundedVoicesFiniteSamplesAndResumesTheSameClip()
        {
            bool enabled=_runner.Audio.Enabled;
            try
            {
                _runner.Audio.SetEnabled(true);yield return null;
                var sources=_runner.GetComponentsInChildren<AudioSource>();Assert.That(sources.Length,Is.EqualTo(5));
                var music=sources.Single(s=>s.loop);var clip=music.clip;Assert.That(clip,Is.Not.Null);
                var samples=new float[clip.samples];Assert.That(clip.GetData(samples,0),Is.True);
                Assert.That(samples.Any(s=>Math.Abs(s)>.01f),Is.True);
                Assert.That(samples.All(s=>!float.IsNaN(s)&&!float.IsInfinity(s)&&Math.Abs(s)<=1),Is.True);
                _runner.Audio.Suspend(true);Assert.That(music.isPlaying,Is.False);
                _runner.Audio.Suspend(false);yield return null;Assert.That(music.clip,Is.SameAs(clip));
                for(int i=0;i<20;i++)_runner.Audio.Play(i%5);
                Assert.That(sources.Count(s=>!s.loop&&s.isPlaying),Is.LessThanOrEqualTo(4));
                LogAssert.NoUnexpectedReceived();
            }
            finally{_runner.Audio.SetEnabled(enabled);}
        }
    }
}
