# GameCore

여러 게임에서 공통으로 쓰는 기반 시스템 패키지. 그래픽 없이도 바로 프로토타입을 만들 수 있게 하는 것이 목표.

- Unity 6 (6000.0 이상), URP 2D 기준
- 의존성: uGUI(TextMeshPro 포함), Newtonsoft JSON (둘 다 유니티 공식 패키지라 자동 설치됨)
- Input System 패키지가 있으면 자동으로 사용하고, 없으면 예전 Input Manager를 사용

---

## 설치 (새 게임 프로젝트에 추가하기)

1. Unity에서 **Window → Package Manager**
2. 좌상단 **+ → Install package from disk...**
3. 이 폴더의 `package.json` 선택

또는 프로젝트의 `Packages/manifest.json`의 `dependencies`에 직접 추가:

```json
"com.jiho.gamecore": "file:C:/git/GameCore"
```

이렇게 연결하면 어느 프로젝트에서 고쳐도 이 폴더의 원본이 바뀐다. (= 모든 게임에 반영)

### 처음 한 번 해야 할 것

- **TMP 기본 폰트**: Window → TextMeshPro → Import TMP Essential Resources (떠오르는 글자에 필요)
- **설정 바꾸기(선택)**: Tools → GameCore → GameCoreConfig 만들기 → `Assets/Resources/GameCoreConfig.asset` 수정

---

## 들어 있는 것

| 모듈 | 하는 일 | 접근 |
|---|---|---|
| Singleton\<T\> | 매니저용 싱글톤 베이스 | `MyManager.Instance` |
| Bootstrapper | 게임 시작 시 매니저 자동 생성 | 자동 |
| EventBus | 시스템 간 이벤트 | `EventBus.Publish(...)` |
| GameManager | 게임 상태, 일시정지, 배속, 히트 스톱 | `GameManager.Instance` |
| PoolManager | 오브젝트 풀 (Scene / Global 범위) | `PoolManager.Instance` |
| ObjectRemover | 오브젝트를 지우는 유일한 통로 (Destroy 대신) | 정적 클래스 |
| SaveManager | JSON 세이브, 오프라인 경과 시간 | `SaveManager.Instance` |
| SaveSlot | 세이브 슬롯 고르기 | `SaveSlot.Select(1)` |
| GameSave | 게임 진행 저장·불러오기 흐름 (상속) | `GameSave<T>` |
| SoundManager | BGM 교차 페이드, 효과음 풀, 볼륨 저장 | `SoundManager.Instance` |
| SceneLoader | 게임 시작과 씬 전환 흐름 (페이드, 진행바, 실패 창) | `SceneLoader.Instance` |
| SceneController | 씬의 진입점 (`Enter`, `Exit`, `SaveNow`) | 씬마다 상속해서 배치 |
| GameStartup | 게임 시작 때 한 번 하는 처리 | 상속한 에셋을 Config에 지정 |
| LoadingScreen / LoadFailureScreen | 로딩·실패 화면의 뼈대 (없으면 임시 화면) | 상속한 프리팹을 Config에 지정 |
| UIManager / UIPopup | 팝업 스택 | `UIManager.Instance` |
| NumberFormatter | 1.23K, 4.5M, 1e30 같은 숫자 표시 | 정적 클래스 |
| Juice | 화면 흔들림, 히트 스톱, 펀치, 떠오르는 글자 | 정적 클래스 |
| CameraFollow | 카메라가 대상을 부드럽게 따라감 (오프셋, 따라붙는 세기) | 카메라에 붙이고 `SetTarget(...)` |
| Placeholder | 코드로 만드는 임시 네모/원 | 정적 클래스 |
| Ease | 이징 함수 | 정적 클래스 |
| GameCoreInput | 새/구 입력 시스템 자동 선택 (최소 기능) | 정적 클래스 |
| DebugPanel | 개발용 치트 패널 (` 또는 F1, 열려 있으면 Esc로 닫음) | `DebugPanel.AddButton(...)` |
| LogRecorder | 로그를 파일로 남김 | 자동 (`Debug.Log*`를 그대로 사용) |
| ConfigAsset | 설정 에셋 기본 클래스 (플레이 중 저장·기본값 복원, 인스펙터 묶음) | 상속하고 값을 선언 |
| 데이터테이블 | CSV 표로 코드를 자동 생성하고, 게임 시작 때 읽어 읽기 전용으로 보관. 인스펙터에서 고쳐 CSV에 저장, 빌드 직전 검사 | `Tables.표이름.Get(id)` |
| 다국어 | 문구 키로 지금 언어의 문구를 꺼냄, 값 끼워 넣기, 언어가 바뀌면 글자·그림을 다시 넣는 컴포넌트, 빌드 직전 검사 | `Loc.Get(키)`, `LocalizedText`, `LanguageManager` |

게임을 시작하면 Hierarchy에 `[GameCore]` 오브젝트가 생기고, 그 아래에 매니저들이 모인다. 부트 씬은 필요 없다. 어느 씬에서 플레이해도 된다. 매니저가 만들어진 뒤의 순서는 [씬 전환과 초기화](#씬-전환과-초기화) 참고.

---

## 사용 예시

### 싱글톤

```csharp
public class CurrencyManager : Singleton<CurrencyManager>
{
    public double Gold;

    // Awake 대신 이걸 오버라이드한다.
    protected override void OnSingletonAwake() { Gold = 0; }
}

CurrencyManager.Instance.Gold += 10;
```

- **중복본**: 이미 인스턴스가 있으면 새로 생긴 것은 꺼진 채 제거되고 경고가 뜬다. `OnEnable`/`Start`/`Update`는 실행되지 않지만 `OnDestroy`는 실행되므로, `OnDestroy`를 오버라이드해서 전역 상태를 되돌릴 때는 `IsDuplicate`를 확인한다.
- **GameCore 매니저는 씬에 배치하지 않는다.** 자동 생성된 것이 먼저라 배치한 것은 중복본이 된다. (`autoBootstrap`을 끄고 직접 `Initialize`를 부를 때만 배치한 것을 쓴다)

### 이벤트

```csharp
public readonly struct GoldChanged
{
    public readonly double Gold;
    public GoldChanged(double gold) { Gold = gold; }
}

void OnEnable()  => EventBus.Subscribe<GoldChanged>(OnGoldChanged);
void OnDisable() => EventBus.Unsubscribe<GoldChanged>(OnGoldChanged);
void OnGoldChanged(GoldChanged e) => label.text = NumberFormatter.Format(e.Gold);

EventBus.Publish(new GoldChanged(gold));
```

GameCore가 발행하는 이벤트: `GameStateChanged`, `GameSpeedChanged`, `SceneLoadStarted`, `SceneLoaded`, `PopupOpened`, `PopupClosed`

### 게임 상태 / 일시정지 / 배속

```csharp
GameManager.Instance.ChangeState(GameState.Playing);
GameManager.Instance.GameSpeed = 2f;
GameManager.Instance.Pause(this);   // 요청자별로 관리됨. 모든 요청자가 Resume해야 풀림
GameManager.Instance.Resume(this);
```

`Time.timeScale`은 직접 바꾸지 말고 GameManager를 통해서만 바꾼다. (일시정지, 배속, 히트 스톱이 서로 꼬이지 않게)

`Pause`를 쓰는 클래스는 `OnDisable`에서도 `Resume`을 호출한다. (비활성화, 풀 반환, 파괴 때 모두 실행된다)

```csharp
void OnDisable()
{
    if (GameManager.HasInstance) GameManager.Instance.Resume(this);
}
```

- **자동 정리**: 파괴된 오브젝트의 요청은 지워진다.
- **자동으로 안 되는 것**: 비활성화만 된 오브젝트, 풀에 반환된 오브젝트, 일반 C# 객체의 요청.
- **게임 시작·씬 전환 중**: 강제로 일시정지된다. 시작할 때 기존 요청은 모두 지워지고(씬을 넘어 살아 있는 오브젝트의 것도), 전환 중에 새로 건 요청은 유지된다. `TogglePause`는 무시되고 `ChangeState`는 전환 뒤의 상태로 예약된다. 이때 `ChangeState`는 기본 요청(`ChangeState(Paused)`, 인자 없는 `Pause()`)만 지운다.
- **씬을 넘어 유지되는 것**: 게임 상태(`GameOver` 등). 새 씬의 `Enter`에서 `ChangeState`로 정한다. 전환이 끝난 뒤의 `ChangeState`는 남은 요청을 모두 지우므로, 늦게 부르면 열려 있는 팝업의 일시정지까지 풀린다.
- 씬이 시작할 때 멈추려면 `TogglePause`가 아니라 `Pause`를 쓴다. (남아 있던 요청이 있으면 `TogglePause`는 반대로 풀어버린다)

### 오브젝트 풀

```csharp
// 1. 풀 선언 (보통 씬 시작 시)
PoolManager.Instance.CreatePool(enemyPrefab, PoolScope.Scene, prewarm: 200, maxSize: 500);
PoolManager.Instance.CreatePool(hitEffectPrefab, PoolScope.Global, prewarm: 30);

// 2. 꺼내기 (Instantiate 대신)
var enemy = PoolManager.Instance.Spawn(enemyPrefab, position);
var fx = PoolManager.Instance.Spawn(hitEffectPrefab, pos, Quaternion.identity, enemy.transform); // 자식으로 붙이기

// 3. 지우기 (Destroy 대신) → 아래 ObjectRemover 참고
ObjectRemover.Remove(enemy);   // enemy에 붙어 있던 fx도 같이 반환된다

public class Enemy : MonoBehaviour, IPoolable
{
    public void OnSpawned()   { hp = maxHp; }   // 상태 초기화는 여기서!
    public void OnDespawned() { }
}
```

- **범위(PoolScope)**
  - `Scene`: 풀을 만든 씬이 내려가면 꺼내져 있던 것까지 회수하고 풀을 비운다. 적, 총알처럼 그 씬에서만 쓰는 것.
  - `Global`: 씬이 바뀌어도 유지된다. 꺼내져 있던 것 중 내려가는 씬의 오브젝트에 붙어 있던 것만 회수한다. 공용 이펙트처럼 어디서나 쓰는 것.
  - 선언 없이 Spawn하면 `Scene`으로 자동 생성되고 에디터에서 경고가 한 번 뜬다.
- **최대 보관 개수(maxSize)**: 이보다 많이 반환되면 남는 것은 파괴된다. 지정하지 않으면 GameCoreConfig의 기본값(1000).
- **자식 반환**: 풀 오브젝트를 반환하면, 그 안에 자식으로 붙어 있던 풀 오브젝트들도 가장 깊은 것부터 먼저 반환된다.
- **크기**: 꺼낼 때마다 만들어졌을 때의 크기로 되돌아온다. 실행 중에 바꾼 크기는 다음 사용에 남지 않는다. 부모에 붙여서 꺼내도 보이는 크기는 프리팹 그대로다.
- **알림 범위**: `OnSpawned`/`OnDespawned`는 그 오브젝트와 자식의 `IPoolable`에 전달된다. 단, 풀에서 따로 꺼내 자식으로 붙인 오브젝트는 자기 알림만 받는다.
- 씬 전환은 SceneLoader로만 한다. 씬이 내려가기 전에 회수하므로, 씬 오브젝트에 붙어 있던 풀 오브젝트가 같이 파괴되지 않는다.

#### 호출 순서

```
꺼낼 때: 위치·부모 설정 → 활성화(Awake → OnEnable) → OnSpawned → Start
반환할 때: OnDespawned → 비활성화(OnDisable)
```

- `Awake`와 `Start`는 그 오브젝트를 처음 쓸 때만 실행되고, 재사용할 때는 다시 실행되지 않는다.
- `OnEnable`은 `OnSpawned`보다 **먼저** 실행된다. 여기서 체력 같은 값을 읽으면 이전에 쓰던 값이 보인다.
- 처음 쓸 때 `Start`는 `OnSpawned` **뒤에** 실행된다. `Start`에서 상태를 초기화하면 `OnSpawned`에서 정한 값을 덮어쓴다.
- 상태 초기화는 `OnSpawned`에서, 자기 컴포넌트를 찾는 일(`GetComponent`)은 `Awake`에서 한다.
- 꺼져 있는 부모 아래로 꺼내면 `Awake`가 부모가 켜질 때까지 미뤄져 `OnSpawned`가 먼저 실행된다. 켜져 있는 부모를 지정한다.

### 오브젝트 지우기 (ObjectRemover)

`Destroy`를 직접 부르지 않는다. 풀 오브젝트든 일반 오브젝트든 전부 이걸로 지운다.

```csharp
ObjectRemover.Remove(go);       // 풀 오브젝트면 반환, 일반 오브젝트면 파괴
ObjectRemover.Remove(go, 2f);   // 2초 뒤에 (게임 시간 기준, 그 사이 이미 반환되어 재사용 중이면 무시)
ObjectRemover.Discard(go);      // 풀로 돌려보내지 않고 폐기
go.Remove();                    // 확장 메서드 버전
```

- **일반 오브젝트를 지울 때**: 안에 붙어 있는 풀 오브젝트들을 먼저 풀로 반환한 뒤 파괴한다. (같이 파괴되지 않게)
- **Discard는 언제?** 실행 중에 컴포넌트를 붙였거나 머티리얼을 바꾸는 등, 다시 쓰면 위험한 상태가 된 풀 오브젝트에만 쓴다. `OnDespawned`는 호출된다.
- **규칙을 어기면**: 풀 오브젝트가 꺼내진 상태로 `Destroy`되면(부모를 `Destroy`해서 같이 사라진 경우 포함) 콘솔에 경고가 뜬다. 이때도 `OnDespawned`는 대신 호출되어 정리 작업은 지켜진다.
- **반환 중에 다시 지우면**: `OnDespawned`에서 이어지는 호출이 같은 오브젝트(또는 반환 중인 부모)를 `Remove`하면 경고 후 무시한다. `Discard`하면 알림을 마친 뒤 풀에 넣지 않고 파괴한다. `OnDespawned`는 반복 호출되지 않는다.

### 세이브

```csharp
[System.Serializable]
public class PlayerData { public double gold; public int level = 1; }

SaveManager.Instance.Save("player", data);
var data = SaveManager.Instance.Load("player", new PlayerData());

// 오프라인 보상
double offline = SaveManager.Instance.SecondsSinceLastSession;
gold += incomePerSecond * offline;
```

- 저장 위치: `Application.persistentDataPath/saves/키.json` (Tools → GameCore → 세이브 폴더 열기)
- 저장 도중 꺼져도 깨지지 않게 임시 파일 → 교체 방식이고, 직전 파일을 `.bak`으로 남긴다. 본 파일이 깨졌으면 `.broken`으로 남기고 백업을 읽는다.
- `Load`는 파일이 없거나 깨졌으면 기본값을 준다. 둘을 구분해야 하면 `Read(key, out value)`의 결과(`SaveReadStatus`)를 본다.
- `Vector3`, `GameObject` 같은 유니티 타입은 그대로 저장하지 말고 `float`, `int`, `string`으로 옮겨 담는다.
- **초기화**: `DeleteAllAndQuit()`은 전부 지우고 이후의 저장을 막은 뒤 게임을 종료한다. (디버그 패널의 삭제 버튼, 플레이 중의 삭제 메뉴가 이것을 쓴다) `DeleteAll()`은 파일만 지우므로 메모리의 데이터를 다시 저장하면 되살아난다. `SaveManager`를 거치지 않는 저장은 막지 않는다.

**게임 진행을 슬롯에 저장하기**: `SaveData`와 `GameSave<T>`를 상속한다.

```csharp
public class MySaveData : SaveData { public long gold; }

public class MySave : GameSave<MySaveData>
{
    protected override int Version => 1;
    protected override void Capture(MySaveData d) => d.gold = _game.Gold;
    protected override void Restore(MySaveData d) => _game.SetGold(d.gold);
}

// 타이틀 씬
SaveSlot.Select(2);
SceneLoader.Instance.Load("Play");

// 플레이 씬: 만들 때 한 번 불러오고, 저장하고 싶은 때 부탁한다
var status = save.Load();       // None이면 새 게임
if (status.IsFailure()) { ... } // 읽기 실패. 이 객체로는 저장되지 않는다
save.RequestSave();             // 프레임 끝의 save.FlushRequest()에서 저장
```

- 슬롯을 고르지 않았으면 불러오지도 저장하지도 않는다. 저장은 `Load`할 때의 슬롯에만 한다. 다른 슬롯에 저장하려면 `SaveTo(번호)`.
- 언제 저장할지는 게임이 정한다. 자동 저장은 없다. 게임을 끌 때는 `SaveNow()`를 바로 부른다.
- 칸을 더하는 것은 그냥 하면 된다. 이름이나 뜻을 바꾸면 `Version`을 올리고 `Migrate`에 한 단계 변환을 적는다.

### 사운드

```csharp
SoundManager.Instance.PlayBGM(bgmClip);
SoundManager.Instance.PlaySFX(coinClip);             // 피치가 ±5% 랜덤으로 흔들림
SoundManager.Instance.PlaySFX(coinClip, 0.6f, 0.1f); // 볼륨 0.6, 피치 ±10%
SoundManager.Instance.SfxVolume = 0.5f;              // 자동 저장
```

- BGM은 곡을 바꾸는 도중에 다시 바꾸거나 꺼도 된다. 꺼지는 중인 곡을 다시 요청하면 그 위치에서 다시 커진다.
- 같은 효과음이 0.03초 안에 다시 요청되면 무시한다. (수십 개가 동시에 터져도 귀가 안 아프게)
- AudioMixer를 쓰려면: 믹서에 Master / BGM / SFX 그룹을 만들고, 각 볼륨을 `MasterVolume`, `BGMVolume`, `SFXVolume` 이름으로 Expose한 뒤 GameCoreConfig에 지정한다.

### 씬 전환과 초기화

```csharp
SceneLoader.Instance.Load("Game");
SceneLoader.Instance.Reload();
```

씬은 File → Build Profiles의 씬 목록에 들어가 있어야 한다.

```
게임 시작: 매니저 생성 → 화면 가림 → 표·다국어 문구 읽기 → GameStartup.Run → 첫 씬 Enter → 내용 켜기 → 화면 밝아짐
씬 전환:   화면 어두워짐 → 이전 씬 Exit → SceneLoadStarted → 씬 로드 → 새 씬 Enter → 내용 켜기 → SceneLoaded → 화면 밝아짐
```

```csharp
// 씬마다 하나. 싱글톤이 아니며 씬과 함께 사라진다.
public class GameSceneController : SceneController
{
    protected override async Awaitable Enter(System.IProgress<float> progress) { await LoadStageData(); }
    protected override async Awaitable Exit() { await SaveStageData(); }  // 선택
    protected override void SaveNow() { /* 종료·백그라운드 때 즉시 저장 */ }  // 선택
}

// 게임 시작 때 한 번. 에셋을 만들어 GameCoreConfig의 Startup 칸에 지정한다. (선택)
[CreateAssetMenu(menuName = "MyGame/Startup")]
public class MyGameStartup : GameStartup
{
    protected override async Awaitable Run(System.IProgress<float> progress) { await LoadPlayerData(); }
}
```

- **씬 구성**: 컨트롤러 오브젝트와 별도로 내용 루트를 만들어 씬 내용을 그 아래에 두고, **꺼둔 상태로 저장**한 뒤 컨트롤러의 Content Root에 지정한다. 내용의 `Awake`/`Start`는 `Enter`가 끝난 뒤에 실행된다.
- **게임 시간을 기다리지 않는다**: 시작·전환 중에는 일시정지 상태다. `Awaitable.WaitForSecondsAsync`, `FixedUpdateAsync`, `Time.deltaTime`을 더하는 반복문은 끝나지 않는다.
- `Enter`와 내용의 첫 `Start`에서 부른 `Load`는 전환 중이라 무시된다.
- 컨트롤러가 없는 씬은 경고만 내고 동작한다. 둘 이상이거나 처리 중 오류가 나면 실패 화면이 뜬다.
- `SceneManager.LoadScene`을 직접 부르면 `Exit`가 실행되지 않는다. 시작·전환 중에 부르면 새 씬의 `Enter`도 실행되지 않고 에러가 남는다.
- `Enter`에서 오래 걸리는 작업은 나눠서 하고 사이에 `await Awaitable.NextFrameAsync()`를 넣는다.

#### 로딩 화면

```csharp
SceneLoader.Instance.Load("Game");                      // 로딩 화면 표시 (기본값)
SceneLoader.Instance.Load("Title", showLoading: false); // 페이드만

// Enter / GameStartup.Run 안에서: 이 단계의 진행률(0~1)을 알린다. 생략해도 된다.
progress.Report(0.5f);

public class MyLoadingScreen : LoadingScreen
{
    [SerializeField] Image fill;
    protected override void SetProgress(float value) => fill.fillAmount = value;
}
```

- 만든 프리팹을 GameCoreConfig의 Loading Screen Prefab에 지정한다. 비워두면 코드로 만든 임시 진행바가 나온다.
- 전환 진행률은 씬 로드 0~70%, `Enter` 70~100%다. 로딩이 끝나면 100%로 만들어 한 프레임 보여주고 숨긴다.
- 게임 시작 때는 처리할 것(`GameStartup` 또는 첫 씬의 컨트롤러)이 있을 때만 표시한다.
- 진행바는 작업이 프레임을 넘겨야 움직인다.

#### 실패 화면

`GameStartup`, `Enter`, `Exit`, 씬 로드에서 예외가 나면 **Retry / Quit** 창이 뜬다. 게임 화면은 가려지고 일시정지 상태로 남는다. 실패시키려면 예외를 던지면 된다.

- **Retry**: 시작 처리에서 실패했으면 `GameStartup`을 다시 실행한다. `Exit`에서 실패했으면 `Exit`부터, 그 뒤라면 씬을 처음부터 다시 불러온다.
- `GameStartup`과 `Exit`는 **두 번 실행해도 문제없게** 작성한다. static 값이나 씬을 넘어 남는 오브젝트는 스스로 정리해야 한다.
- 네트워크처럼 끝나지 않을 수 있는 작업은 게임에서 제한 시간을 두고 예외를 던진다.
- 직접 만들려면 `LoadFailureScreen`을 상속하고 버튼에 `Retry`, `Quit`를 연결해 GameCoreConfig에 지정한다.

### 팝업

```csharp
public class LevelUpPopup : UIPopup
{
    protected override void OnOpened() { /* 선택지 채우기 */ }
}

var popup = UIManager.Instance.Show(levelUpPopupPrefab);  // 같은 프리팹은 재사용
popup.Closed += p => Debug.Log("닫힘");
```

- 팝업 프리팹은 UI → Panel 로 만들고 UIPopup을 상속한 컴포넌트를 붙인다.
- `pauseGame`이 켜진 팝업이 열려 있는 동안 게임이 멈춘다.
- Esc로 맨 위 팝업부터 닫힌다.

### 숫자 표시

```csharp
NumberFormatter.Format(1234);       // "1.23K"
NumberFormatter.Format(1e40);       // "10ab"
NumberFormatter.FormatTime(3725);   // "1h 02m"
```

### 손맛 (Juice)

```csharp
Juice.Shake(0.3f);                         // 카메라 흔들기 (작은 타격 0.1~0.3, 큰 충격 0.5~1)
Juice.HitStop(0.04f);                      // 0.04초 멈칫
Juice.Punch(coinIcon.transform);           // 크기 펀치
Juice.Text("+100", worldPos, Color.yellow);// 떠오르는 글자
Juice.Text(damage, worldPos);              // 숫자는 1.2K처럼 자동 축약
```

- 카메라를 따라다니게 하려면 [카메라 따라가기](#카메라-따라가기)의 `CameraFollow`를 쓴다. 직접 만든다면 그 스크립트는 부모 오브젝트에 두고 카메라를 자식으로 두자. (흔들림과 충돌하지 않게)
- 떠오르는 글자에 한글을 쓰려면 한글 TMP 폰트 에셋을 만들어 `FloatingText.DefaultFont`에 지정한다.

### 카메라 따라가기

```csharp
var follow = Camera.main.gameObject.AddComponent<CameraFollow>(); // 인스펙터에서 붙여도 된다
follow.SetTarget(player.transform);   // 대상에 바로 붙는다 (snap: false면 부드럽게 옮겨감)
follow.Offset = new Vector2(0.3f, 0.2f);
follow.FollowX = 0f;                  // 가로는 지연 없이 고정
follow.FollowY = 6f;                  // 세로는 부드럽게
follow.Snap();                        // 순간 이동 (부활, 씬 시작 등)
follow.enabled = false;               // 따라가기 멈춤
```

| 설정 | 뜻 |
|---|---|
| Offset Space | `ScreenRatio`: x 1 = 화면 반폭, y 1 = 화면 반높이. 해상도와 무관하고 줌하면 같이 늘고 준다 (직교 카메라 전용) / `World`: 월드 유닛 |
| Offset | 카메라 중심이 대상에서 떨어지는 정도. +x면 카메라가 오른쪽 → 대상은 화면 왼쪽에 보인다 |
| Follow X / Follow Y | 따라붙는 세기. 클수록 빨리 붙고, 0이면 지연 없이 고정. 프레임레이트와 무관하다 |
| Use Unscaled Time | 켜면(기본) 일시정지·히트 스톱 중에도 실제 시간으로 따라간다 |

- **카메라 자신이 아니라 부모(Rig)를 움직인다.** 카메라에 붙이면 처음 실행될 때 부모 `Camera Rig`를 만들어 카메라를 그 아래로 옮긴다. `ScreenShake`가 카메라 자신을 흔들기 때문에 같은 오브젝트를 움직이면 둘이 충돌한다. 직접 만든 Rig(카메라가 아닌 오브젝트)에 붙이면 그 오브젝트를 움직인다.
- 다른 스크립트가 대상을 다 움직인 뒤에 따라가도록 `LateUpdate`에서 아주 늦게(실행 순서 10000) 실행된다.
- 켜질 때와 `SetTarget`(기본)에서는 대상에 바로 붙는다. 대상이 없거나 파괴되면 그 자리에서 멈춘다.
- Rigidbody로 움직이는 대상이 떨려 보이면 그 Rigidbody의 Interpolate를 켠다. (카메라 문제가 아니다)
- 원근 카메라에서 `ScreenRatio`를 쓰면 경고를 한 번 띄우고 월드 유닛으로 처리한다.

### 임시 도형

```csharp
var player = Placeholder.Square(Vector3.zero, Color.cyan, 1f, "Player");
var coin   = Placeholder.Circle(new Vector3(2, 0, 0), Color.yellow, 0.5f, "Coin");
```

### 디버그 패널

```csharp
System.IDisposable _cheat;
void OnEnable()  => _cheat = DebugPanel.AddButton("골드 +1000", () => gold += 1000, "경제");
void OnDisable() => _cheat?.Dispose();

DebugPanel.AddLabel(() => $"적 수: {enemies.Count}", "전투");
DebugPanel.AddToggle("무적", () => invincible, v => invincible = v, "전투");

// 같은 섹션에서 잇달아 넣은 항목의 줄 이름(row)이 같으면 가로로 나란히 놓인다 (버튼과 토글)
DebugPanel.AddButton("골드 +1000", AddGold, "경제", row: "재화");
DebugPanel.AddButton("보석 +10", AddGems, "경제", row: "재화");
```

에디터와 Development Build에서만 나타난다. 정식 빌드에서는 호출해도 아무 일도 일어나지 않는다.

### 로그 파일

따로 호출할 것은 없다. 지금처럼 `Debug.Log` / `LogWarning` / `LogError`를 쓰면 파일에 남는다. (정식 빌드 포함)

| 환경 | 위치 (`Application.persistentDataPath` 아래) |
|---|---|
| 빌드 | `logs` (Windows: `%USERPROFILE%\AppData\LocalLow\회사명\게임명\logs`) |
| 에디터 | `logs-editor` (Tools → GameCore → 로그 폴더 열기) |

- 경고와 에러는 바로 적는다. 일반 로그는 최근 30줄만 기억했다가 에러(예외 포함)가 날 때 그 앞에 적는다.
- 같은 경고·에러가 반복되면 횟수만 센다. 10, 100, 1000번째와 게임을 벗어나거나 끝낼 때 횟수를 적는다.
- 실행마다 파일 하나, 최근 10개만 남는다. 파일 하나는 약 5MB까지만 적는다.
- 파일은 플레이어의 기기에만 남고 전송되지 않는다.
- 기록 시작 전의 로그와 게임이 통째로 튕기는 순간은 남지 않을 수 있다. 그때는 유니티의 `Player.log`를 본다. 릴리스 빌드에서는 호출 위치에 줄 번호가 없을 수 있다.
- Android·iOS에서는 파일을 꺼내기 어렵다. (실제 기기 확인 전) WebGL에서는 기록하지 않는다.
- 끄려면 GameCoreConfig의 Enable Log Recorder를 끈다.

### 설정 에셋 (ConfigAsset)

조절할 수치를 담는 ScriptableObject를 `ConfigAsset`으로 상속하면 아래가 저절로 된다.

```csharp
[CreateAssetMenu(menuName = "Game/플레이어 설정")]
public class PlayerConfig : ConfigAsset
{
    [ConfigGroup("캐릭터")]
    [Range(1f, 20f)] public float moveSpeed = 6f;
    public float jumpHeight = 2f;                 // 다음 ConfigGroup 전까지 같은 묶음

    [ConfigGroup("삽/파기", "파는 범위는 Game 뷰에 보인다.")]
    public float digDistance = 1.5f;

    [ConfigGroup("흘러내림/흙", Inline = true)]   // 클래스 변수의 안쪽 값을 접지 않고 바로 보임
    public FlowParams dirtFlow = new FlowParams();
}
```

게임 코드는 에셋을 그대로 참조해서 읽는다 (`config.moveSpeed`).

- **플레이 중에 바꾼 값은 임시다.** 인스펙터 위의 "저장"을 누르면 지금 값이 기본값이 되고 디스크에 저장된다. "기본값 복원"은 플레이 중에도 마지막으로 저장한 값으로 바로 돌린다. 저장하지 않고 플레이를 멈추면 기본값으로 돌아가고, 되돌린 에셋을 로그로 알린다.
- 플레이 밖에서 바꾼 값은 일반 에셋처럼 바로 기본값이 된다.
- 저장·복원은 에셋 객체를 덮어쓰므로 게임이 들고 있는 참조는 그대로 반영된다.
- **묶음**: `[ConfigGroup("이름")]`은 `[Header]`처럼 그 변수부터 다음 `ConfigGroup` 전까지를 접었다 펴는 묶음에 넣는다. `"삽/파기"`처럼 `/`로 안쪽 묶음을 만든다. 같은 이름이 여러 곳에 있으면 처음 나온 자리에 합친다. 첫 `ConfigGroup`보다 앞의 변수는 맨 위에 묶음 없이 보인다. 펼침 상태는 에디터를 껐다 켜도 남는다.
- 묶음은 화면에서만 나누므로 묶음을 바꿔도 저장된 값은 그대로다. (변수 이름을 바꾸면 값이 사라지는 것은 일반 유니티와 같다)
- 다른 인스펙터 안에 설정 에셋을 보여 주려면 에디터 코드에서 `SerializedObject`를 만들어 `Update()` → `ConfigLayout.Draw(so)` → `ApplyModifiedProperties()` 순서로 부른다. 인스펙터를 직접 만들려면 `ConfigAssetEditor`를 상속한다.

### 데이터테이블

쓰는 법: CSV를 `Assets/Data/Tables/`에 넣고 저장하면 끝이다. 도구가 알아서 만든다.

| 만드는 것 | 위치 (기본값) |
|---|---|
| 표 코드 `ShovelTable.cs` (행 클래스 `ShovelRow`, 표 클래스 `ShovelTable`) | `Assets/Scripts/Generated/Tables/` |
| 모든 표 접근 `Tables.cs` | `Assets/Scripts/Generated/Tables/` |
| 표 에셋 `Shovel.asset` | `Assets/Data/Generated/Tables/` |
| 목록 `TableList.asset` | `Assets/Data/Generated/Resources/` |
| 표 양식 `ShovelFormat.asset` (사람이 고침) | `Assets/Data/TableFormats/` |
| id 기록 `ShovelIds.asset` (지우지 않음, Git에 올림) | `Assets/Data/Generated/IdRecords/` |

- 파일 이름이 표 이름이다(`Shovel.csv` → `Tables.Shovel`). 영어 대문자로 시작, 영어·숫자만.
- 생성 파일은 고치지 않는다. CSV를 저장할 때마다 다시 만들어진다. 내용이 같으면 다시 쓰지 않아 컴파일도 없다.
- 머리줄에 문제가 있으면(형식 오타 `flaot`, 없는 enum, 코드에 쓸 수 없는 열 이름 등) 그 표는 코드를 만들지 않고 **이전 코드를 그대로 둔다**. 파일·열을 콘솔에 알린다.
- CSV를 지우면 그 표의 코드와 표 에셋도 지운다. 도구는 생성 폴더 안의, 자기가 만든 파일만 고치고 지운다.
- 플레이 중에 CSV를 저장하면 값·줄 변경은 바로 반영된다. 열을 바꾸거나 표를 더하거나 지운 것은 경고만 하고 멈춘 뒤에 반영한다(플레이 중 컴파일 방지).
- 코드가 바뀌는 것은 열을 바꿀 때뿐이다. 줄(id)을 더하거나 빼도 코드는 그대로라 컴파일이 없다. 코드에서 특정 id가 필요하면 글자로 적는다(`Get("iron")`).
- 폴더와 네임스페이스는 Tools > GameCore > DataTableConfig 만들기로 설정 에셋을 만들어 바꾼다. 없으면 위 기본값.
- 손으로 다시 맞추려면 Tools > GameCore > 표 다시 만들기.

CSV 배치 (엑셀에서 "CSV UTF-8"로 저장):

| | A열 | B열부터 |
|---|---|---|
| 1행 | (무시) | 열마다 한국어 짧은 이름 (무시) |
| 2행 | (무시) | 열 이름 (영어 camelCase). `#`으로 시작하면 메모 열이라 무시 |
| 3행 | (무시) | 형식: `int` `float` `double` `bool` `string` `enum:형식이름`, 목록은 `int[]`처럼 뒤에 `[]` |
| 4행~ | 줄마다 한국어 이름 (무시) | 데이터. 목록은 `1;2;3` |

```csharp
var iron = Tables.Shovel.Get("iron");          // 없으면 에러 로그와 null
float range = iron.digRange;                    // 값은 읽기만 된다
if (Tables.Shovel.TryGet(savedId, out var row)) { ... }   // 없을 수도 있는 id
foreach (var r in Tables.Shovel.Rows) { ... }   // CSV 순서
var exp = Tables.Level.Get(3).exp;              // id 열이 없는 표는 첫 열이 키 (숫자도 됨)
```

- 키: `id` 열이 있으면 그 열(영어 소문자·숫자·밑줄, 영어 소문자로 시작), 없으면 첫 번째 열. 키가 겹치면 오류.
- **빈 칸은 오류다.** 줄 전체가 빈 줄도 오류다. "없음"을 어떻게 적을지는 게임이 정한다.
- 숫자는 PC 지역 설정과 상관없이 소수점 `.`으로 읽는다. bool은 `true`/`false` (엑셀의 `TRUE`/`FALSE`도 됨). enum은 이름 그대로.
- 읽는 시점: `SceneLoader`가 `GameStartup.Run` 전에 `Resources/TableList`의 표를 모두 읽는다. 그래서 `Run` 안에서 바로 쓸 수 있다. 그 전에 쓰면 원인을 적은 예외가 난다.
- 오류가 있으면 게임을 시작하지 않고 실패 화면에 표·행·열을 보여 준다. 에디터에서는 CSV를 고치고 "다시 시도"를 누르면 다시 읽는다.
- 에디터에서는 플레이를 시작할 때 CSV로 표 에셋을 채운다. 빌드에는 CSV가 들어가지 않고, 빌드 직전에 CSV로 채운 표 에셋이 들어간다.
- 열 이름으로도 값을 꺼낼 수 있다: `row["digRange"]` (디버그 보기, 열마다 같은 처리용).
- 키가 같은 줄은 다시 읽어도 같은 객체다. 게임이 들고 있는 줄에도 새 값이 반영된다.

#### 표 에셋 인스펙터에서 고치기

원본은 CSV 하나다. 표 에셋(`Assets/Data/Generated/Tables/Shovel.asset`)을 고르면 줄마다 접었다 펴는 모양으로 보이고, 칸 이름은 CSV 1행의 한국어 이름이다.

- 고친 값은 플레이 중에도 바로 게임에 반영된다.
- **"저장 (CSV에 쓰기)"를 눌러야 CSV에 남는다.** 값이 바뀐 칸만 고치고 1행·A열·메모(`#`) 열·줄 순서·다른 칸은 그대로 둔다.
- 저장하지 않은 값은 플레이를 시작·멈출 때, CSV가 바뀔 때, 빌드 직전에 CSV 값으로 돌아가고, 버려진 칸을 로그로 알린다. "CSV에서 다시 읽기"로 바로 버릴 수도 있다.
- 엑셀이 CSV를 열고 있으면 쓸 수 없다. 닫고 다시 저장한다. 표 에셋을 채운 뒤 엑셀에서 CSV를 고쳤으면 덮어쓰지 않고 멈춘다.
- 줄 추가·삭제와 키 수정은 엑셀에서 한다. 인스펙터에서는 키 칸을 고칠 수 없다.

#### 표 양식 (`ShovelFormat.asset`)

표마다 하나, 도구가 만들고 열 목록을 CSV에 맞춘다(새 열은 기본 양식으로 추가, 사라진 열은 "CSV에 없음" 표시). 사람은 열마다 다음을 고친다. 코드 생성과 값 변환에는 쓰지 않아 고쳐도 컴파일되지 않는다.

| 항목 | 뜻 |
|---|---|
| 설명 | 표 에셋 인스펙터에서 칸에 마우스를 올리면 보이는 글 |
| 칸 모양 | 기본 / 슬라이더(숫자 열, 범위 필요) / 드롭다운(글자 열) |
| 값의 범위 | 슬라이더의 양 끝. 플레이 시작, CSV 저장, 빌드 직전에 범위 밖 값을 **경고만** 한다 |
| 드롭다운 목록 | 직접 적은 값, 또는 다른 표의 키 목록(한국어 이름과 함께 보임) |

#### id 기록과 은퇴

`id` 열이 있는 표는 한 번이라도 생긴 id를 `ShovelIds.asset`에 기록한다. 세이브에는 id만 저장하므로, 쓰던 id가 사라지거나 다른 것을 가리키면 옛 세이브가 깨진다.

- CSV에서 id가 사라지면 경고하고, 표 에셋 인스펙터에 사라진 id와 "은퇴" 버튼이 보인다. 지운 것이면 은퇴, 실수면 CSV에 되돌린다.
- 은퇴한 id를 다시 쓰면 경고한다.
- `DataTableConfig`의 **"출시됨"**을 켜면(데모·게임을 공개한 날) 위 두 경우에 빌드가 멈춘다. 켜기 전에는 경고만 한다.

#### 빌드 직전 처리

빌드를 누르면 저절로 한다. 빌드하지 않고 해 보려면 Tools > GameCore > 빌드 전 표 검사.

1. 표 코드가 CSV와 맞는지 확인한다. 열을 바꾸고 코드를 다시 만들지 않았으면 멈춘다(빌드 중에는 컴파일할 수 없음).
2. 모든 표 에셋을 CSV로 채운다. 빈 칸, 키 겹침, id 형식 같은 오류면 멈춘다.
3. CSV 폴더의 모든 표가 `TableList`에 있는지 확인한다.
4. 값의 범위(경고)와 id 기록(출시 뒤에는 멈춤)을 검사한다.

### 다국어

플레이어가 보는 글자는 코드나 씬에 직접 쓰지 않고 **문구 키**를 쓴다. 문구는 언어별 CSV에 적는다.

| 만드는 것 | 위치 (기본값) |
|---|---|
| 문구 CSV (사람이 고침) | `Assets/Data/Text/ko/`, `Assets/Data/Text/en/` … 언어 폴더 안에 분야별 파일 (`ko/conversation.csv`) |
| 빌드용 언어별 문구 에셋 `ko.asset` | `Assets/Data/Generated/Resources/Text/` (문구 CSV를 저장할 때, 빌드 직전에 도구가 만듦) |
| 설정 `LocalizationConfig.asset` (선택) | `Assets/Resources/` (Tools > GameCore > LocalizationConfig 만들기) |

문구 CSV 배치 (엑셀에서 "CSV UTF-8"로 저장): **머리줄 없이** 줄마다 A열 키, B열 문구. C열부터는 무시한다(메모용). 데이터테이블과 달리 1행 이름·A열 이름·형식 행이 없다.

| A열 (키) | B열 (문구) |
|---|---|
| `ui_shop_buy_0001` | `{item}을(를) 골드 {gold}개에 샀습니다` |
| `ui_reward_gold_0001` | `골드 {gold}개를 얻었습니다` |

- **키 형식**: `대분류_중분류_소분류_번호`처럼 영어 소문자·숫자 조각을 밑줄로 잇고 마지막은 번호. 형식이 다르면 검사에서 경고한다. 한 언어 안에서 키가 겹치면 오류(파일이 달라도).
- **기준 언어**: 설정의 언어 목록 첫 번째(기본 한국어 `ko`). 기준 언어는 문구 칸을 비울 수 없다. 다른 언어에 키가 없거나 칸이 비어 있으면 기준 언어 문구로 대신 보여 주고 경고한다.
- 빈 줄, 빈 키는 오류다. 칸 안의 쉼표·줄바꿈·따옴표는 엑셀이 저장하는 그대로 읽는다.
- 문구 CSV 폴더는 표 CSV 폴더(`Assets/Data/Tables/`) 밖에 둔다.

```csharp
string title = Loc.Get("ui_shop_title_0001");
string message = Loc.Get("ui_shop_buy_0001", ("item", Loc.Get(row.nameKey)), ("gold", row.price));   // 순서 상관없음

[SerializeField] LocalizedText rewardText;            // 화면 글자는 컴포넌트에 키와 값을 넘긴다
rewardText.Set("ui_reward_gold_0001", ("gold", 150));
rewardText.SetValues(("gold", 300));                  // 키는 그대로, 값만

LanguageManager.SetLanguage("en");                    // 플레이어가 고름 (저장됨)
LanguageManager.ClearSavedChoice();                   // "자동": OS 언어를 따라감
foreach (var language in LanguageManager.Languages) { /* language.code, language.displayName */ }
```

- **문구를 이어 붙이지 않는다** (`Loc.Get(...) + 150` 금지). 값은 이름·값 묶음으로 넘긴다. `{이름}`에 값을 넘기지 않았거나 넘긴 값이 문구에 없으면 경고. 글자 `{`는 `{{`로 적는다.
- 값은 PC 지역 설정과 상관없이 글자로 바꾼다(소수점 `.`). 숫자 모양(쉼표, 소수 자리)과 복수형은 아직 없다.
- 키 상수는 만들지 않는다. 코드의 `Loc.Get("키")`·`.Set("키")`와 글자 컴포넌트의 키 오타는 빌드 직전 검사가 잡는다.
- 로그, 디버그 패널, 치트 버튼은 문구 키를 쓰지 않아도 된다.
- **읽는 시점**: `SceneLoader`가 표 다음, `GameStartup.Run` 전에 읽는다. 그 전에 `Loc.Get`을 부르면 원인을 적은 예외. 문구 CSV에 오류가 있으면 실패 화면.
- **처음 언어**: 플레이어가 고른 적이 있으면 그 언어(PlayerPrefs `GameCore.Language`), 없으면 OS 언어, 지원하지 않으면 기준 언어.
- 메모리에는 지금 언어와 기준 언어 문구만 올린다. 에디터에서는 CSV를 바로 읽고, 플레이 중에 문구 CSV를 저장하면 바로 다시 읽어 화면에 반영한다. 빌드에는 CSV가 들어가지 않고 빌드 직전에 만든 언어별 에셋이 들어간다.
- 언어가 바뀌면 `LanguageChanged` 이벤트가 발행된다(처음 읽을 때도, Previous는 null).

#### 글자 컴포넌트 (`LocalizedText`)

TMP 글자에 붙인다. 글자가 정해져 있으면 인스펙터에 키만 적고(옆에 기준 언어 문구가 미리 보임), 값이 들어가면 코드에서 `Set`으로 넘긴다.

- 언어가 바뀌면 다시 넣는다. 꺼져 있는 동안 바뀌었으면 켜질 때 넣는다.
- `LocalizationConfig`에 언어별 TMP 폰트를 넣으면 폰트도 바꾼다(비우면 원래 폰트).
- 다국어가 필요 없는 글자(숫자만 보이는 칸 등)에는 `NotLocalized`를 붙인다. 부모에 붙이면 아래 글자도 모두 빠진다.

#### 글자가 들어간 그림 (`LocalizedImage`)

UI Image나 SpriteRenderer에 붙인다.

- 언어별 그림을 한 폴더에 두고 이름 끝에 언어 코드를 붙인다: `button_a_ko`, `button_a_en`. (언어별 하위 폴더 없음)
- 컴포넌트에는 기준 언어 그림(`_ko`) 하나만 넣는다. 같은 폴더에서 이름으로 다른 언어 그림을 찾아 **직접 연결**해 저장한다. 다시 찾는 때: 인스펙터에서 기준 그림을 바꿀 때, 언어 코드로 끝나는 그림이 들어올 때(프리팹·열린 씬), 빌드 직전(프리팹)과 씬을 빌드할 때, 플레이를 시작할 때(씬).
- 그 언어 그림이 없으면 기준 언어 그림을 보여 주고 경고한다.
- 직접 연결이라 그 UI가 올라와 있는 동안 모든 언어 그림이 함께 메모리에 올라온다. 언어별 그림이 많아지면 방식을 바꾼다(GameCore 안쪽만 고침).

#### 다국어 검사

빌드를 누르면 저절로 한다. 빌드하지 않고 해 보려면 Tools > GameCore > 다국어 검사(프리팹, 열린 씬, 코드).

| 빌드를 멈춤 (오류) | 경고만 |
|---|---|
| 문구 CSV 오류 (키 겹침, 빈 키·빈 줄, 기준 언어의 빈 문구, UTF-8 아님) | 키 형식 |
| 글자 컴포넌트·코드에 적힌 키가 기준 언어에 없음 | 언어 사이에 빠지거나 남는 키, 번역이 빈 칸 |
| `LocalizationConfig` 위치, 문구 에셋 폴더가 Resources 밖 | 다른 언어 그림이 없음, 그림 이름이 `_ko`로 끝나지 않음 |
| | `LocalizedText`·`NotLocalized` 없는 TMP 글자 (Dev 폴더 제외, 문구 CSV가 하나도 없으면 찾지 않음) |

---

## 규칙

- 매니저가 아닌 클래스에 싱글톤을 쓰지 않는다.
- `OnEnable`에서 구독한 이벤트는 `OnDisable`에서 해제한다.
- `Time.timeScale`은 GameManager로만 바꾼다.
- 풀에서 꺼내는 오브젝트의 상태 초기화는 `OnSpawned`에서 한다.
- 오브젝트는 `Destroy`로 직접 지우지 않고 `ObjectRemover`로 지운다.
- 풀은 `CreatePool`로 범위(Scene / Global)를 선언하고 쓴다.
- 이 패키지에는 외부 라이브러리(DOTween, UniTask 등)를 넣지 않는다. 필요하면 게임 프로젝트에 설치한다.
- 플레이어가 보는 글자는 문구 키로 넣고(`LocalizedText`, `Loc.Get`), 문구를 이어 붙이지 않는다.
