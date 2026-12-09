using DefenceWeb.Presentation;
using UnityEngine;

namespace DefenceWeb.Game
{
    [CreateAssetMenu(menuName = "DefenceWeb/Presentation Settings")]
    public sealed class PresentationSettings : ScriptableObject
    {
        [Header("Hero / 영웅 모션 (초, rad/s)")]
        public HeroMotionTuning Hero = new HeroMotionTuning();
        [Header("Combat feedback / 전투 표시 (초)")]
        public FeedbackTuning Feedback = new FeedbackTuning();
        [Range(.6f, 2)] public float OverlayScale = 1.3f;
        [Range(0, 80)] public float DamageRise = 24;
        [Header("Effects / 효과 지속 시간 (초, 판정과 무관)")]
        [Range(.1f, 3)] public float RuinSeconds = .7f;
        [Range(.1f, 3)] public float MeteorSeconds = .9f;
        [Range(.1f, 3)] public float RepairSeconds = 1.1f;
        [Range(.1f, 3)] public float SlamSeconds = .5f;
        [Range(.02f, 1)] public float FrostLineSeconds = .2f;
        [Range(.1f, 2)] public float FrostBurstSeconds = .4f;
        [Range(.02f, 1)] public float SoldierLineSeconds = .14f;
        [Header("Audio / 기본 음량 (저장된 사용자 음악 볼륨 우선)")]
        [Range(0, 1)] public float DefaultMusicVolume = .35f;
        [Range(0, 1)] public float CannonVolume = .55f;
        [Range(0, 1)] public float EffectVolume = .45f;
        [Range(.02f, .5f)] public float CannonSoundInterval = .09f;
        [Header("UI / 인트로·메뉴")]
        [Range(1, 30)] public float IntroSeconds = 10;
        [Range(5, 100)] public float MenuScrollSensitivity = 35;

        public void Validate()
        {
            if (Hero == null) Hero = new HeroMotionTuning();
            if (Feedback == null) Feedback = new FeedbackTuning();
            Hero.Validate(); Feedback.Validate();
            OverlayScale = CameraInputSettings.Bound(OverlayScale, .6f, 2, 1.3f);
            DamageRise = CameraInputSettings.Bound(DamageRise, 0, 80, 24);
            RuinSeconds = CameraInputSettings.Bound(RuinSeconds, .1f, 3, .7f);
            MeteorSeconds = CameraInputSettings.Bound(MeteorSeconds, .1f, 3, .9f);
            RepairSeconds = CameraInputSettings.Bound(RepairSeconds, .1f, 3, 1.1f);
            SlamSeconds = CameraInputSettings.Bound(SlamSeconds, .1f, 3, .5f);
            FrostLineSeconds = CameraInputSettings.Bound(FrostLineSeconds, .02f, 1, .2f);
            FrostBurstSeconds = CameraInputSettings.Bound(FrostBurstSeconds, .1f, 2, .4f);
            SoldierLineSeconds = CameraInputSettings.Bound(SoldierLineSeconds, .02f, 1, .14f);
            DefaultMusicVolume = CameraInputSettings.Bound(DefaultMusicVolume, 0, 1, .35f);
            CannonVolume = CameraInputSettings.Bound(CannonVolume, 0, 1, .55f);
            EffectVolume = CameraInputSettings.Bound(EffectVolume, 0, 1, .45f);
            CannonSoundInterval = CameraInputSettings.Bound(CannonSoundInterval, .02f, .5f, .09f);
            IntroSeconds = CameraInputSettings.Bound(IntroSeconds, 1, 30, 10);
            MenuScrollSensitivity = CameraInputSettings.Bound(MenuScrollSensitivity, 5, 100, 35);
        }
        private void OnValidate() => Validate();
    }
}
