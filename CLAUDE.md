# GameCore 패키지 개발 규칙

이 폴더는 여러 유니티 게임 프로젝트가 공유하는 로컬 UPM 패키지(`com.jiho.gamecore`)다.
수정하면 이 패키지를 연결한 모든 게임에 반영되므로, 특정 게임에만 필요한 코드는 넣지 않는다.

## 환경
- Unity 6 (6000.0 이상), URP 2D, C# 9
- 테스트용 프로젝트: `C:/git/New Project` (Assets/_GameCoreTest/GameCoreSmokeTest.cs)
- 런타임 코드: `Runtime/` (어셈블리 `GameCore.Runtime`, 네임스페이스 `GameCore`)
- 에디터 코드: `Editor/` (어셈블리 `GameCore.Editor`, 네임스페이스 `GameCore.Editor`)

## 규칙
- 외부 라이브러리(DOTween, UniTask, Odin 등)에 의존하지 않는다. 유니티 공식 패키지만 허용 (`package.json`의 dependencies에 명시).
- Input System은 선택 의존성이다. 관련 코드는 `#if GAMECORE_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM`으로 감싸고, 입력은 `GameCoreInput`을 통해서만 읽는다.
- 싱글톤(`Singleton<T>`)은 매니저에만 쓴다. 초기화는 `Awake`가 아니라 `OnSingletonAwake`를 오버라이드한다.
- 새 매니저를 추가하면 `Bootstrapper.Initialize`의 생성 순서에 넣는다. 앞에서 만든 매니저만 의존할 수 있다.
- 시작 순서는 `Bootstrapper` → `GameStartup` → `SceneController.Enter`다. 남을 참조하거나 데이터를 읽는 초기화는 `Awake`/`Start`에 넣지 않고 이 흐름에서 호출한다. `Awake`는 자기 컴포넌트 준비에만 쓴다.
- 씬 전환은 `SceneLoader`로만 한다. 시작·전환 중에는 게임이 멈춰 있으므로 게임 시간을 기다리지 않는다.
- 시간이 걸리는 흐름은 코루틴 대신 `Awaitable`을 쓰고, `Application.exitCancellationToken`으로 플레이 종료를 처리한다.
- 오브젝트 파괴는 `ObjectRemover`(Remove / Discard)를 통해서만 한다. 패키지 내부에서도 풀 오브젝트를 `Destroy`로 직접 지우지 않는다.
- 풀은 `PoolManager.CreatePool`로 범위(`PoolScope.Scene` / `PoolScope.Global`)를 선언한다. 반환 시 자식 풀 오브젝트는 깊은 것부터 먼저 반환되어야 한다.
- `Time.timeScale`은 `GameManager`에서만 바꾼다. 연출(흔들림, 펀치, 떠오르는 글자, 페이드)은 `Time.unscaledDeltaTime`을 쓴다.
- static 상태를 가진 클래스는 `GameCoreSession.Register(초기화함수)`로 플레이 시작 시 초기화되게 한다. (도메인 리로드를 꺼도 안전하도록)
- 이벤트는 `readonly struct`로 정의하고 `Runtime/Events/GameCoreEvents.cs`에 모은다. `OnEnable`에서 구독, `OnDisable`에서 해제.
- `using System;`과 `using UnityEngine;`을 함께 쓰면 `Object`, `Random`이 모호해지므로 `System.Action`처럼 전체 이름을 쓰거나 별칭을 둔다.
- 공개 API에는 한국어 XML 주석(`/// <summary>`)과 짧은 사용 예시를 단다.
- `.meta` 파일은 유니티가 만든다. 직접 만들거나 지우지 않는다. (Git에는 함께 커밋)
- 기능을 추가하거나 바꾸면 `README.md`의 표와 예시도 같이 고친다.
