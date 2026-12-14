using System;
using DefenceWeb.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static DefenceWeb.Game.UI.UiFactory;

namespace DefenceWeb.Game.UI
{
    public sealed partial class Hud
    {
        private RectTransform _safe,_dock,_drawer,_commands,_menuPanel,_menuContent,_introPanel;
        private GameObject _menu,_intro,_benchmarkBlocker;
        private Text _menuTitle,_introTitle,_introCopy,_introTimer;
        private Button _introAction;
        private bool _buildOpen,_commandsOpen,_menuWasPaused;
        private int _layoutWidth,_layoutHeight,_lastIntroShot=-1;
        private Rect _lastSafe;
        private CommandMode _lastMode;
        private bool _victoryShown;
        private ScrollRect _menuScroll;
        public bool ModalOpen => _menu!=null&&_menu.activeSelf || !_runner.Flow.Started;

        private void SetupResponsive()
        {
            var root=_canvas.transform;
            _safe=Rect("SafeArea",root);_safe.anchorMin=Vector2.zero;_safe.anchorMax=Vector2.one;_safe.offsetMin=_safe.offsetMax=Vector2.zero;
            for(int i=root.childCount-1;i>=0;i--){var child=root.GetChild(i);if(child!=_safe)child.SetParent(_safe,false);}
            _drawer=(RectTransform)_safe.Find("BuildBar");_commands=(RectTransform)_safe.Find("KingdomCommands");
            _drawer.gameObject.SetActive(false);_commands.gameObject.SetActive(false);
            _safe.Find("TopButtons2").gameObject.SetActive(false);
            _dock=MakeImage("CommandDock",_safe,Panel).rectTransform;Row(_dock,6);
            MakeButton("Build",_dock,"건설",()=>{_buildOpen=!_buildOpen;_commandsOpen=false;_runner.Controller.SetHeroPanel(false);_runner.Controller.Select(null);},21);
            MakeButton("Hero",_dock,"영웅",()=>{_buildOpen=_commandsOpen=false;_runner.Controller.SetHeroPanel(!_runner.Controller.HeroPanelOpen);},21);
            MakeButton("Commands",_dock,"지휘",()=>{_commandsOpen=!_commandsOpen;_buildOpen=false;_runner.Controller.SetHeroPanel(false);},21);
            MakeButton("Help",_dock,"도움·설정",OpenHelp,19);
            _menu=MakeImage("Modal",_safe,new Color(.08f,.12f,.09f,.72f)).gameObject;Fill((RectTransform)_menu.transform,0);
            _menuPanel=MakeImage("MenuPanel",_menu.transform,Panel).rectTransform;
            _menuTitle=MakeLabel("Title",_menuPanel,"",28,TextAnchor.MiddleLeft);_menuTitle.rectTransform.Anchor(new Vector2(0,1),new Vector2(1,1),new Vector2(.5f,1),new Vector2(-22,-12),new Vector2(-80,52));
            var close=MakeButton("Close",_menuPanel,"닫기",CloseMenu,20);((RectTransform)close.transform).Anchor(new Vector2(1,1),new Vector2(1,1),new Vector2(1,1),new Vector2(-12,-12),new Vector2(72,52));
            var viewport=MakeImage("Viewport",_menuPanel,new Color(1,1,1,.01f)).rectTransform;viewport.anchorMin=Vector2.zero;viewport.anchorMax=Vector2.one;viewport.offsetMin=new Vector2(12,12);viewport.offsetMax=new Vector2(-12,-78);viewport.gameObject.AddComponent<RectMask2D>();
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.horizontal=false;scroll.viewport=viewport;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=_runner.Presentation.MenuScrollSensitivity;_menuScroll=scroll;
            _menuContent=Rect("Content",viewport);_menuContent.anchorMin=new Vector2(0,1);_menuContent.anchorMax=new Vector2(1,1);_menuContent.pivot=new Vector2(.5f,1);_menuContent.sizeDelta=Vector2.zero;Column(_menuContent,12);var fit=_menuContent.gameObject.AddComponent<ContentSizeFitter>();fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;scroll.content=_menuContent;_menu.SetActive(false);
            _intro=MakeImage("Introduction",_safe,new Color(.08f,.13f,.09f,.24f)).gameObject;Fill((RectTransform)_intro.transform,0);
            _introPanel=MakeImage("IntroCard",_intro.transform,Panel).rectTransform;Column(_introPanel,12);
            _introTitle=MakeLabel("Title",_introPanel,"",30,TextAnchor.MiddleCenter);_introTitle.Height(90);
            _introCopy=MakeLabel("Copy",_introPanel,"",22,TextAnchor.MiddleCenter);_introCopy.Height(86);
            _introTimer=MakeLabel("Time",_introPanel,"",18,TextAnchor.MiddleCenter);_introTimer.Height(30);
            _introAction=MakeButton("Begin",_introPanel,"건너뛰기",()=>{if(!_runner.Flow.IntroComplete)_runner.SkipIntro();else {_runner.BeginGame();_intro.SetActive(false);}},23,Primary);_introAction.Height(58);
            MakeButton("IntroSound",_introPanel,"소리 켜기 / 끄기",()=>_runner.Audio.SetEnabled(!_runner.Audio.Enabled),18).Height(48);
            _benchmarkBlocker=MakeImage("BenchmarkInputBlocker",_safe,new Color(0,0,0,0)).gameObject;
            Fill((RectTransform)_benchmarkBlocker.transform,0);
            _benchmarkPanel.transform.SetParent(_benchmarkBlocker.transform,false);
            var cancel=MakeButton("CancelBenchmark",_benchmarkBlocker.transform,"측정 중단",()=>_runner.CancelBenchmark(),20);
            Position((RectTransform)cancel.transform,0,16,220,60,new Vector2(.5f,0));
            _benchmarkBlocker.SetActive(false);
            Layout();
        }
        private static void Grid(RectTransform rt){var grid=rt.gameObject.AddComponent<GridLayoutGroup>();grid.spacing=new Vector2(8,8);grid.padding=new RectOffset(8,8,8,8);grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;}
        private static void Position(RectTransform rt,float x,float y,float width,float height,Vector2 anchor){rt.Anchor(anchor,anchor,anchor,new Vector2(x,y),new Vector2(width,height));}
        private void Layout()
        {
            _layoutWidth=Screen.width;_layoutHeight=Screen.height;_lastSafe=Screen.safeArea;
            bool portrait=Screen.height>Screen.width;
            var scaler=_canvas.GetComponent<CanvasScaler>();scaler.referenceResolution=portrait?new Vector2(720,1280):new Vector2(1280,720);scaler.matchWidthOrHeight=portrait?0:1;
            _safe.anchorMin=new Vector2(_lastSafe.xMin/Mathf.Max(1,Screen.width),_lastSafe.yMin/Mathf.Max(1,Screen.height));_safe.anchorMax=new Vector2(_lastSafe.xMax/Mathf.Max(1,Screen.width),_lastSafe.yMax/Mathf.Max(1,Screen.height));_safe.offsetMin=_safe.offsetMax=Vector2.zero;
            Canvas.ForceUpdateCanvases();float w=_safe.rect.width,h=_safe.rect.height;
            Position((RectTransform)_safe.Find("Status"),12,-12,portrait?w-24:400,portrait?168:176,new Vector2(0,1));_status.fontSize=portrait?20:18;
            Position((RectTransform)_safe.Find("TopButtons"),portrait?12:-12,portrait?-192:-12,portrait?w-24:500,58,portrait?new Vector2(0,1):new Vector2(1,1));
            Position(_dock,0,8,Mathf.Min(w-24,820),64,new Vector2(.5f,0));
            int cols=portrait?2:4;var grid=_drawer.GetComponent<GridLayoutGroup>();grid.constraintCount=cols;float drawerWidth=Mathf.Min(w-24,900);grid.cellSize=new Vector2((drawerWidth-16-(cols-1)*8)/cols,66);Position(_drawer,0,82,drawerWidth,16+Mathf.Ceil(_builds.Count/(float)cols)*74,new Vector2(.5f,0));
            var commands=_commands.GetComponent<GridLayoutGroup>();commands.constraintCount=portrait?2:3;float commandWidth=Mathf.Min(w-24,620);commands.cellSize=new Vector2((commandWidth-16-(commands.constraintCount-1)*8)/commands.constraintCount,60);Position(_commands,0,82,commandWidth,portrait?220:152,new Vector2(.5f,0));
            Position((RectTransform)_heroPanel.transform,0,82,Mathf.Min(w-24,620),330,new Vector2(.5f,0));
            Position((RectTransform)_selected.transform,0,82,Mathf.Min(w-24,620),216,new Vector2(.5f,0));
            Position((RectTransform)_modeBanner.transform,0,portrait?-262:-82,Mathf.Min(w-24,600),108,new Vector2(.5f,1));
            Position((RectTransform)_fusionPanel.transform,0,0,Mathf.Min(w-24,620),260,new Vector2(.5f,.5f));
            Position((RectTransform)_resultPanel.transform,0,0,Mathf.Min(w-24,540),240,new Vector2(.5f,.5f));
            Position((RectTransform)_toastBox.transform,0,portrait?425:315,Mathf.Min(w-24,640),76,new Vector2(.5f,0));
            Position(_menuPanel,0,0,Mathf.Min(w-24,720),Mathf.Min(h-24,780),new Vector2(.5f,.5f));
            Position(_introPanel,0,24,Mathf.Min(w-24,660),390,new Vector2(.5f,0));
            Position((RectTransform)_benchmarkPanel.transform,0,-12,Mathf.Min(w-24,650),86,new Vector2(.5f,1));
        }
        private void UpdateResponsive()
        {
            if(_layoutWidth!=Screen.width||_layoutHeight!=Screen.height||_lastSafe!=Screen.safeArea){if(_runner.ActiveBenchmark!=null)_runner.CancelBenchmark("화면 크기가 바뀌어 측정을 취소했습니다");Layout();}
            _benchmarkBlocker.SetActive(_runner.ActiveBenchmark!=null);
            if(_benchmarkBlocker.activeSelf)_benchmarkBlocker.transform.SetAsLastSibling();
            var c=_runner.Controller;if(c.Mode!=_lastMode){if(c.Mode!=CommandMode.None)_buildOpen=_commandsOpen=false;_lastMode=c.Mode;}
            _drawer.gameObject.SetActive(_buildOpen);_commands.gameObject.SetActive(_commandsOpen);
            if(_buildOpen||_commandsOpen)_selected.SetActive(false);
            var flow=_runner.Flow;_intro.SetActive(!flow.Started);
            _menuScroll.scrollSensitivity=_runner.Presentation.MenuScrollSensitivity;
            if(!flow.Started){_intro.transform.SetAsLastSibling();int shot=flow.IntroComplete?3:flow.Shot;if(shot!=_lastIntroShot){_lastIntroShot=shot;string[] titles={"숲 끝에서 시작된 작은 왕국","다가오는 침공에 맞서","이제, 당신의 왕국으로","작은 성에서, 당신의 왕국으로"};string[] copies={"고요한 변경에, 당신의 성이 깨어납니다.","성벽을 세우고 영웅과 함께 방어선을 지키세요.","짓고, 지키고, 다시 일어서는 이야기.","건설하고 방어하세요. 진행 상황은 이 기기에 저장됩니다.\n탭으로 선택 · 드래그로 이동 · 두 손가락 확대"};_introTitle.text=titles[shot];_introCopy.text=copies[shot];_introAction.SetText(shot==3?"나의 왕국 시작하기":"건너뛰기");if(shot==3)_runner.Rig.Recenter();}_introTimer.text=flow.IntroComplete?"VERDANT KEEP":$"{Math.Ceiling(flow.IntroSeconds-flow.IntroElapsed)}초";}
            if(_runner.Sim.State==GameState.Result&&!_victoryShown){_victoryShown=true;if(_runner.Sim.Result.Win)_runner.Audio.Play(4);}if(_runner.Sim.State!=GameState.Result)_victoryShown=false;
        }
        private void OpenMenu(string title)
        {
            if(!_menu.activeSelf)_menuWasPaused=_runner.Paused;_runner.Paused=true;
            foreach(Transform child in _menuContent){child.gameObject.SetActive(false);UnityEngine.Object.Destroy(child.gameObject);}
            _menuTitle.text=title;_menu.SetActive(true);_menu.transform.SetAsLastSibling();_menuContent.anchoredPosition=Vector2.zero;
            Paragraph("아래로 스크롤하여 더 보기",36);
        }
        private void CloseMenu(){_menu.SetActive(false);_runner.Paused=_menuWasPaused;}
        private void Paragraph(string value,float height=100){var label=MakeLabel("Paragraph",_menuContent,value,21,TextAnchor.UpperLeft);label.Height(height);}
        private Button MenuButton(string text,Action action,float height=58){var b=MakeButton("Action",_menuContent,text,action,21);b.Height(height);return b;}
        private void OpenRoster()
        {
            OpenMenu("왕국을 지킬 한 명");Paragraph("준비 중 한 명만 출전합니다. 전투 중에는 교체할 수 없습니다.\n카룬의 영혼 성장은 교체해도 보존됩니다.",70);
            foreach(var id in GameConfig.HeroRosterOrder){var d=GameConfig.HeroRoster[id];Paragraph($"{d.Name} · {d.Title}\n{d.Description}\n체력 {d.Hp} · 공격력 {d.Damage} · 사거리 {d.Reach}",125);var b=MenuButton(_runner.Sim.Hero.Id==id?"출전 중":d.Name+" 출전",()=>{_runner.Controller.SelectHero(id);CloseMenu();});b.interactable=_runner.Sim.State==GameState.Preparation&&_runner.Sim.Hero.Id!=id;}
        }
        private void OpenSkills()
        {
            var h=_runner.Sim.Hero;OpenMenu(h.Def.Name+" · 스킬");Paragraph("자동 OFF에서 QWER 버튼으로 직접 사용합니다.\n대상 지정 스킬은 적 또는 땅을 선택한 뒤 확정하세요.",74);
            foreach(var key in h.Skills){var d=h.Def.Skill(key);Paragraph($"{key} · {d.Name}   재사용 {d.Cooldown}초\n{d.Description}",118);}
        }
        private void OpenRecovery()
        {
            OpenMenu("왕국 복구");var plan=_runner.Sim.GetRecoveryPlan();Paragraph($"폐허 {plan.Buildings.Count}곳 · 전체 비용 {Cost(plan.Cost)}\n강화·합성·특화를 유지합니다. 준비 단계에서 복구할 수 있습니다.",85);
            foreach(var b in plan.Buildings){int id=b.Id;var button=MenuButton($"{b.Def.Name} Lv.{b.Level} · {Cost(TowerRules.RepairCost(b))}",()=>{_runner.Controller.Select(_runner.Sim.ById(id));_runner.Controller.RepairSelected();OpenRecovery();});button.interactable=_runner.Sim.RepairError(b)==null;}
            if(plan.Error!=null)Paragraph(plan.Error,60);MenuButton("전체 복구",()=>{_runner.Controller.RecoverAll();CloseMenu();}).interactable=plan.Error==null;
        }
        private void OpenReset()
        {
            OpenMenu("왕국 진행 초기화");Paragraph("이 기기의 웨이브·자원·건물·강화·합성·영웅 성장과 이전 백업을 초기화합니다. 다른 기기나 사이트 접근 권한에는 영향을 주지 않습니다.\n초기화한 진행은 되돌릴 수 없습니다.",150);
            bool agreed=false;Button confirm=null;var agree=MenuButton("□ 진행 삭제에 동의합니다",()=>{});agree.onClick.RemoveAllListeners();agree.onClick.AddListener(()=>{agreed=!agreed;agree.SetText((agreed?"☑":"□")+" 진행 삭제에 동의합니다");confirm.interactable=agreed;});confirm=MenuButton("초기화하고 다시 시작",()=>{if(!agreed)return;_runner.ResetKingdom();CloseMenu();});confirm.interactable=false;MenuButton("취소",CloseMenu);
        }
        private void OpenHelp()
        {
            OpenMenu("플레이 방법 · 설정");
            var wave=_runner.Sim.WaveConfig;string roster="이번 침공";
            for(int role=1;role<=4;role++) if(wave.Roles[role]>0)roster+=$"\n{GameConfig.EnemyRoles[role].Name} {wave.Roles[role]}마리";
            if(wave.Boss){var boss=GameConfig.BossPatterns[Mathf.Clamp((_runner.Sim.Wave+4)/5,1,4)];roster+="\n"+boss.Name+" · "+boss.Hint;}
            Paragraph(roster,wave.Boss?220:140);Paragraph("준비 중 건설·강화·이동·합성을 하세요. 전투 중에는 수리와 스킬로 방어합니다.\n주술사: 지팡이·녹색 회복 원, 먼저 제거하세요.\n돌격 늑대: 노란 돌진선, 성벽·보병·빙결로 막으세요.\n방패병: 정면 피해 감소, 측후방·메테오로 공략하세요.\n슬라임: 작은 둘로 분열, 분열 후 광역 공격이 효과적입니다.\n보스는 5: 강타, 10: 직선 3연타, 15: 두 지점 포격, 20: 십자 뒤 대각선 폭발입니다. 예고 원에서 피하세요. 패배해도 왕국은 유지됩니다.",450);
            Paragraph("탭: 선택/목표 · 드래그: 지도 이동 · 두 손가락: 확대\nPC: QWER 영웅 스킬 · M 메테오 · F 수리 · T 회전 · ESC 취소",85);
            MenuButton(_runner.Audio.Enabled?"소리 켜짐":"소리 꺼짐",()=>{_runner.Audio.SetEnabled(!_runner.Audio.Enabled);OpenHelp();});
            MenuButton($"배경음 볼륨 {_runner.Audio.Volume*100:0}% · 눌러 변경",()=>{_runner.Audio.SetVolume(_runner.Audio.Volume>=.99f?0:Mathf.Min(1,_runner.Audio.Volume+.15f));OpenHelp();});
            MenuButton(_runner.DamageNumbers?"피해 숫자 표시 켜짐":"피해 숫자 표시 꺼짐",()=>{_runner.DamageNumbers=!_runner.DamageNumbers;OpenHelp();});
            MenuButton("영웅 선택",OpenRoster);MenuButton("영웅 스킬 설명",OpenSkills);MenuButton("왕국 복구",OpenRecovery);
            Paragraph("자동 저장·이전 백업은 이 기기에 보관됩니다. 오프라인 생산은 기기 시각 기준 최대 2시간입니다. 서버 저장·기기 간 동기화는 아직 지원하지 않습니다.",100);
            MenuButton("진행 저장",()=>{_runner.Save();OpenHelp();});MenuButton("왕국 진행 초기화",OpenReset);
            Paragraph("성능 측정은 현재 왕국과 분리된 시험 전투입니다. 결과는 화면·Console과 기기의 benchmarks 폴더에 저장됩니다. 앱 전환·화면 회전 시 취소됩니다. 실제 휴대폰 결과로 모바일 성능을 판단하세요.",132);
            if(_runner.LastBenchmark!=null)Paragraph(_runner.LastBenchmark.ToString(),210);
            foreach(int n in new[]{500,1000,2000})MenuButton($"적 {n}마리 성능 측정",()=>{CloseMenu();_runner.StartBenchmark(n);});
        }
    }
}
