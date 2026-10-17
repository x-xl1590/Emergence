using System.Collections.Generic;
using Perception.Ending;
using Perception.Senses;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>每个 60 秒阶段的 10/20/30 秒增量波次；死亡保留现存危险，重开当前阶段编排。</summary>
    public sealed class StarfieldFinalWaves : MonoBehaviour
    {
        [SerializeField] private EndingBattle _battle;
        [SerializeField] private EndingProjectile _prefab;
        [SerializeField] private Transform[] _emitters;
        [SerializeField] private Sprite _shadowSprite,_angelSprite;
        [SerializeField] private Material _spriteMaterial;
        [SerializeField] private RuntimeAnimatorController _shadowController;
        private readonly List<EndingProjectile> _shots=new List<EndingProjectile>();
        private readonly List<StarfieldFinalEnemy> _enemies=new List<StarfieldFinalEnemy>();
        [Tooltip("星野探索主角的图片；终局仍以它的显示高度为基准，闭眼或切换到菱形也不改变比例。")]
        [SerializeField] private SpriteRenderer _playerVisual;
        [Tooltip("石天使原图透明边距的补偿倍率，只调整可见图片，不改变碰撞。")]
        [SerializeField, Min(.01f)] private float _angelVisualScale = 1.56f;
        private int _segment=-1,_initial;private float _last;private bool _twenty,_thirty,_ascending;
        public int EmittedCount {get;private set;}
        public int InitialCount=>_initial;
        public bool TwentyFired=>_twenty;
        public bool ThirtyFired=>_thirty;
        private void Update()
        {
            if(_battle.CurrentPhase==EndingBattle.Phase.Ascent){if(!_ascending){_ascending=true;foreach(var shot in _shots)if(shot!=null)shot.Ascend();ClearEnemies();}return;}
            if(_battle.CurrentPhase==EndingBattle.Phase.Cinematic||_battle.CurrentPhase==EndingBattle.Phase.Result||_battle.CurrentPhase==EndingBattle.Phase.EmptyWalk){Clear();return;}
            if(!_battle.CanTakeHits)return;
            float elapsed=_battle.StageElapsed;
            if(_segment!=_battle.Segment||elapsed+.05f<_last){_segment=_battle.Segment;_initial=0;_twenty=_thirty=false;}
            _last=elapsed;
            while(_initial<30&&elapsed>=(_initial+1)/3f){Spawn(_emitters[_initial%4].position,_battle.PlayerBody.position,SenseKind.Vision,false);_initial++;}
            if(!_twenty&&elapsed>=20f){_twenty=true;Volley(30,false);for(int i=0;i<5;i++)Spawn(_emitters[i%4].position,_battle.PlayerBody.position,SenseKind.Hearing,true);}
            if(!_thirty&&elapsed>=30f)
            {
                _thirty=true;Volley(30,true);
                for(int i=0;i<4;i++)Spawn(new Vector2((i<2?-1:1)*(_battle.HalfWidth-.4f), (i%2==0?-1:1)*2f),_battle.PlayerBody.position,SenseKind.Hearing,true);
                _enemies.RemoveAll(e=>e==null);
                if(_enemies.Count==0&&(_battle.Retained&SenseKind.Vision)!=0){Enemy(false,new Vector2(0,_battle.HalfHeight-1));Enemy(true,new Vector2(0,-_battle.HalfHeight+1));}
            }
            _shots.RemoveAll(s=>s==null);
        }
        private void Volley(int count,bool vision)
        {
            for(int i=0;i<count;i++)
            {
                int side=i%4;Vector2 origin=_emitters[side].position;
                float a=(i/4f)*.29f;Vector2 target=new Vector2(Mathf.Sin(a)*_battle.HalfWidth*.7f,Mathf.Cos(a)*_battle.HalfHeight*.7f);
                Spawn(origin,target,vision?SenseKind.Vision:(i%2==0?SenseKind.Touch:SenseKind.Smell),false);
            }
        }
        private void Spawn(Vector2 origin,Vector2 target,SenseKind kind,bool homing)
        {
            if((_battle.Retained&kind)==0)return;
            var shot=Instantiate(_prefab,origin,Quaternion.identity,transform);float speed=homing?1.25f:1.6f+_segment*.2f;
            Color tint=kind==SenseKind.Vision?new Color(.75f,.85f,1):kind==SenseKind.Hearing?new Color(1,.8f,.45f):kind==SenseKind.Touch?new Color(.75f,.55f,1):new Color(.5f,.9f,.7f);
            shot.Launch(_battle,kind,(target-origin).normalized*speed,_battle.Diameter*.8f,.52f,.8f,24f,tint,30f);
            if(homing)shot.gameObject.AddComponent<StarfieldHoming>().Configure(_battle,shot,speed);
            _shots.Add(shot);EmittedCount++;
        }
        private void Enemy(bool angel,Vector2 position)
        {
            var g=new GameObject(angel?"石像_注视静止":"影兽_持续追踪");g.SetActive(false);g.transform.SetParent(transform);g.transform.position=position;
            var visual=new GameObject("Character Sprite");visual.transform.SetParent(g.transform,false);
            var r=visual.AddComponent<SpriteRenderer>();r.sprite=angel?_angelSprite:_shadowSprite;r.sharedMaterial=_spriteMaterial;r.sortingOrder=8;
            // 只缩放图片，终局两种敌人与本场景玩家等高；不改变碰撞和移动。
            float parentScale=Mathf.Abs(g.transform.lossyScale.y);
            visual.transform.localScale=Vector3.one*PlayerVisualHeight()*(angel?_angelVisualScale:1f)/Mathf.Max(.01f,r.sprite.bounds.size.y*parentScale);
            var e=g.AddComponent<StarfieldFinalEnemy>();g.GetComponent<CircleCollider2D>().radius=.28f;e.Configure(_battle,angel);
            if(!angel&&_shadowController!=null){var animator=visual.AddComponent<Animator>();animator.runtimeAnimatorController=_shadowController;g.AddComponent<Perception.World.FourDirectionAnimator>();}
            g.SetActive(true);_enemies.Add(e);
        }
        private float PlayerVisualHeight()
        {
            if(_playerVisual==null)
            {
                var animator=_battle.PlayerBody.GetComponentInChildren<Animator>(true);
                if(animator!=null)_playerVisual=animator.GetComponent<SpriteRenderer>();
                if(_playerVisual==null)_playerVisual=_battle.PlayerBody.GetComponentInChildren<SpriteRenderer>(true);
            }
            // 读 Sprite 的尺寸，即使玩家暂时闭眼隐藏图片，也能得到同一比例。
            return _playerVisual!=null&&_playerVisual.sprite!=null
                ?_playerVisual.sprite.bounds.size.y*Mathf.Abs(_playerVisual.transform.lossyScale.y)
                :_battle.Diameter;
        }
        private void ClearEnemies(){foreach(var e in _enemies)if(e!=null)Destroy(e.gameObject);_enemies.Clear();}
        private void Clear(){foreach(var s in _shots)if(s!=null)Destroy(s.gameObject);_shots.Clear();ClearEnemies();}
    }
}
