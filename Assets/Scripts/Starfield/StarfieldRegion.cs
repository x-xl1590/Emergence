using System.Collections;
using Perception.Player;
using Perception.Senses;
using Perception.UI;
using Perception.World;
using Perception.AI;
using UnityEngine;
namespace Perception.Starfield
{
    /// <summary>表格 01～08 的一次性局部演出。只锁本段所需对象；取消或死亡恢复控制。</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class StarfieldRegion : MonoBehaviour
    {
        public enum Action { Arrival, Crossroads, Listen, FalseDoor, Smell, ShadowWarning, RainPreview, Reward, Checkpoint }
        [SerializeField] private Action _action;
        [SerializeField] private PlayerController _player;
        [SerializeField] private ScreenTextPresenter _text;
        [SerializeField] private PlayerRespawn _respawn;
        [SerializeField] private Transform _checkpoint;
        [SerializeField] private PlayerCameraFollow _follow;
        [SerializeField] private Transform[] _lookTargets;
        [SerializeField] private SoundEmitter[] _sources;
        [SerializeField] private EnemyBrain[] _enemies;
        [SerializeField] private StarfieldWeatherEmitter _bridge;
        [SerializeField] private SpriteRenderer _image;
        [SerializeField] private Sprite _litSprite;
        [SerializeField] private Canvas[] _hud;
        [SerializeField] private float _seconds = 3f;
        private Health _health;
        private bool _locked;
        private bool[] _hudWasEnabled;
        private Vector3 _cameraStart;
        public bool Completed { get; private set; }
        public bool Running { get; private set; }
        private void Awake() { _health=_player.GetComponent<Health>(); }
        private void OnEnable() { if(_health != null) _health.Died+=Cancel; }
        private void OnDisable() { if(_health != null) _health.Died-=Cancel; Cancel(); }
        private void OnTriggerEnter2D(Collider2D c) => Enter(c);
        private void OnTriggerStay2D(Collider2D c) => Enter(c);
        private void Enter(Collider2D c)
        {
            if(Completed||Running||Time.timeScale<=0||!_player.isActiveAndEnabled||_health.IsDead||c.attachedRigidbody!=_player.GetComponent<Rigidbody2D>())return;
            if(_action==Action.Smell && !_player.GetComponent<SenseController>().IsEnabled(SenseKind.Smell)) return;
            StartCoroutine(Play());
        }
        private void Lock()
        {
            _locked=true;_player.GetComponent<ActorMotor2D>().Stop();_player.enabled=false;
            _hudWasEnabled=new bool[_hud.Length];for(int i=0;i<_hud.Length;i++){_hudWasEnabled[i]=_hud[i].enabled;_hud[i].enabled=false;}
        }
        private IEnumerator Play()
        {
            Running=true;
            if(_litSprite != null && _image != null)_image.sprite=_litSprite;
            if(_action==Action.Arrival)
            { Lock(); yield return new WaitForSeconds(_seconds); }
            else if(_action==Action.Crossroads)
            {
                if(_checkpoint!=null)_respawn.TrySetRespawnPoint(_player,_checkpoint);
                Lock();_cameraStart=_follow.transform.position;_follow.enabled=false;
                foreach(var target in _lookTargets)
                {
                    Vector3 from=_follow.transform.position,to=new Vector3(target.position.x,target.position.y,_cameraStart.z);
                    for(float t=0;t<1f;t+=Time.deltaTime){_follow.transform.position=Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,t));yield return null;}
                    yield return new WaitForSeconds(.45f);
                }
                _follow.transform.position=_cameraStart;_follow.enabled=true;_follow.SnapToTarget();
            }
            else if(_action==Action.Listen)
            { foreach(var source in _sources)source.StartLoop(); }
            else if(_action==Action.FalseDoor)
            {
                if(_player.GetComponent<SenseController>().IsEnabled(SenseKind.Hearing)) _text.Show("“这一次，往这边。”");
                if(_image!=null)
                {
                    Vector3 scale=_image.transform.localScale;
                    for(float t=0;t<1.4f;t+=Time.deltaTime)
                    { _image.color=new Color(.7f,.85f,1f,1f-t/1.4f);_image.transform.localScale=scale*(1f+t*.22f);_image.transform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(t*32f)*5f);yield return null; }
                    _image.enabled=false;
                }
            }
            else if(_action==Action.ShadowWarning)
            {
                Lock();_text.Show("闭眼后，离开旧位置",1);
                foreach(var enemy in _enemies){enemy.enabled=false;enemy.GetComponent<ActorMotor2D>().Stop();}
                yield return new WaitForSeconds(_seconds);_health.ProtectFor(1f);Unlock();yield return new WaitForSeconds(1f);
                foreach(var enemy in _enemies)enemy.enabled=true;
            }
            else if(_action==Action.RainPreview)
            {
                _bridge.Harmless=true;_bridge.Emit();_bridge.enabled=false;
                yield return new WaitForSeconds(_seconds);
                _bridge.Harmless=false;_bridge.enabled=true;_health.ProtectFor(1f);
            }
            else if(_action==Action.Checkpoint)
            { if(_respawn.TrySetRespawnPoint(_player,_checkpoint))_health.Revive(1f); }
            // Smell/Reward 的线索由真实气味与可推箱承担；这里只记录区域到达，不自动收箱或传送。
            Completed=true;Running=false;Unlock();
        }
        private void Unlock()
        {
            if(!_locked)return;_locked=false;
            if(_hudWasEnabled!=null)for(int i=0;i<_hud.Length;i++)if(_hud[i]!=null)_hud[i].enabled=_hudWasEnabled[i];
            if(_player!=null&&!_health.IsDead)_player.enabled=true;
            if(_follow!=null&&!_follow.enabled){_follow.enabled=true;_follow.SnapToTarget();}
        }
        private void Cancel()
        {
            StopAllCoroutines();
            if(Running && _action==Action.ShadowWarning)foreach(var enemy in _enemies)if(enemy!=null)enemy.enabled=true;
            if(Running && _action==Action.RainPreview && _bridge!=null){_bridge.Harmless=true;_bridge.enabled=true;}
            Running=false;Unlock();
        }
    }
}
