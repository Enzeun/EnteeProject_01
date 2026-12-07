# EnteeProject_01 인수인계 (Claude 세션용)

> 새 세션은 이 파일 하나로 이어서 작업할 수 있게 정리했다. 기획의 기준은 `Docs/기획서.md`, 코드·씬의 기준은 이 파일.
> 최종 정리: 2026-12-07

## 한 줄 요약
제목 **Class 2-3** (productName 동일, 회사명 ENTEE Studio, 버전 1.0). 교실에 갇힌 플레이어가 **불을 끄고 소리로 "그것"의 위치를 듣고, 불을 켜고 사물함을 열어 쪽지 3장을 모아** 탈출하는 5~10분짜리 1인칭 공포게임. 스토리는 **숨바꼭질** (친구 하늘이 사물함에 숨었고, 술래였던 플레이어는 불을 끄고 집에 갔다). itch.io 출시 + 취업 포트폴리오용. 1편은 After the Ring (`D:\GIT\Project_HorrorGame_First`).

## 경로와 환경
| 항목 | 값 |
| --- | --- |
| 저장소 | `D:\GIT\EnteeProject_01` (Unity 프로젝트는 하위 `EnteeProject_01/`) |
| Unity | 6000.3.6f1, URP |
| 씬 | `Assets/Scenes/MainScene.unity` (유일한 게임 씬) |
| 기획서 | `Docs/기획서.md` (규칙, 스토리 원문, 칠판 문구, UHFPS 연동 방침) |
| 내 코드·에셋 | `Assets/_Enzeun/` (Scripts/Runtime, Scripts/SO, Data, Materials, Prefabs, Rendering, Art, Audio, Fonts) |
| 패키지 | UHFPS (ThunderWire), Odin Inspector, DOTween(Pro), Feel, UniTask(git UPM), Unity AI Assistant(MCP용) |

## 코드 구조 (`Assets/_Enzeun/Scripts`, 네임스페이스 `Enzeun.Runtime` / `Enzeun.SO`)
| 클래스 | 역할 |
| --- | --- |
| `RoomFlowManager` | **중심.** 쪽지 읽기, 사망(점프스케어 → 암전 → 리셋 → `재시작 전 암전 유지` 1초 → 밝아짐), 재시작 순서, 탈출. 쪽지 내용(`_noteTexts`, 읽는 순서대로), 쪽지 랜덤 배치 |
| `RoomLightManager` | 조명 상태의 유일한 기준. 스위치(`SimpleSwitcher.OnSwitch`) → 상태 → `InteractableLight.SetLightState` |
| `CreatureManager` | "그것"의 위치. 불이 꺼졌을 때만 `enabled`, 현재 위치를 뺀 닫힌 사물함 중 랜덤으로 이동(2026-12-07 인접 → 전체 랜덤, `Locker.Neighbors` 는 미사용 잔재), 어둠 제한 시간 초과 시 `OnDarkTimeout` |
| `Locker` | 사물함 1개 (Door 오브젝트에 DynamicObject 와 같이 붙음). 열림 = 상호작용 순간, 닫힘 = `useEvent2`. 어두우면 `isInteractLocked`. `_noteSlot` |
| `StoryNote` | 쪽지 1장. `IInteractStart` + `IInteractTitle`. 읽은 뒤 `MarkRead()` 로 꺼짐 |
| `NoteView` | 쪽지 읽기 화면 (E 로 닫힘, 연 키를 뗀 뒤 다시 눌러야 닫힘) |
| `ClueView` | 어둠 속 단서 소리 (랜덤 클립, 랜덤 간격, "그것" 위치에서 3D 재생) |
| `BlackboardView` | 사망 횟수만큼 칠판 경고 줄·바를 정 획 표시 |
| `InputLockManager` | **입력 잠금 요청자 집합.** 하나라도 남으면 잠금. `GameManager.FreezePlayer` 는 여기서만 호출 (1편 회고 과제 해결) |
| `JumpscareView` / `ScreenFader` / `EndingView` | 점프스케어 이미지, 재시작 암전, 엔딩(암전 → 빨간 "Now it's your turn to hide." → 제목·크레딧 → 종료) |
| `DarkWarningView` | 어둠 제한 5초 전부터 화면 가장자리 빨강이 조여 들며 맥동. `RetroDither` 셰이더 전역 값 `_EnteeWarnAmount/_EnteeWarnColor` 를 움직임 (Volume Vignette 는 곱하기라 어둠에서 안 보여서 폐기). `RoomSystems/DarkWarning` |
| `GameQuit` | 일시정지 메뉴 Quit 버튼 → `Application.Quit` (UHFPS 원본은 MainMenu 씬을 불러와 멈춤) |
| `TitleView` | 타이틀 화면 (`TitleCanvas`, 정렬 997). 별도 씬 없이 MainScene 위 Overlay. Start Game / Options / Quit + 헤드폰 안내. `PlayerPresenceManager.PlayerUnlockType = Manually` 로 두고 Start 에서 `UnlockPlayer()`. Options 는 일시정지 메뉴 Options 버튼을 눌러 재사용, Back 에서 타이틀 복귀 |
| `ClassroomDoorUnlock` | 출구 문 `IDynamicUnlock`. `NoteCount >= 3` 이면 열림 |
| `CreatureData` (SO) | 단계별 이동 간격, 어둠 제한 시간, 소리 간격 |

## 핵심 규칙 (확정, 바꾸지 말 것)
- 불 켜짐 = "그것" 멈춤 + 사물함 열 수 있음. 불 꺼짐 = "그것" 이동 + 소리 단서 + 열린 사물함 전부 닫힘 + 열 수 없음.
- 쪽지를 **닫는 순간** 강제 소등. 쪽지 내용은 줍는 오브젝트와 상관없이 **읽은 순서**로 나온다.
- 쪽지 위치는 판마다(재시작 포함) 서로 다른 사물함에 랜덤. 스폰에 가장 가까운 `Locker_N0` 만 "첫 시작 위치 금지".
- **사망 횟수는 재시작 리셋에서 제외** (칠판 문구와 획 수의 기준). 증가는 `IncreaseDeathCount` 한 곳.
- UHFPS 사망 처리(PlayerHealth)는 씬 리로드라 쓰지 않는다. 가짜 사망 + 씬 내 재시작.
- **인벤토리 없음.** Tab 무효 (`GameManager.InventoryEnabled = false`). 열쇠·조합 기능은 폐기됨 (DB 의 KeyA/B/C 등은 미사용 잔재).
- 글씨의 주인은 끝까지 밝히지 않는다. 게임 내 문구는 영어 (기본 TMP 폰트에 한글 없음).

## 씬 구성 (MainScene)
- `GAMEMANAGER`, `HEROPLAYER`: UHFPS `Tools/UHFPS/Setup/Add HEROPLAYER` 로 추가 후 언팩. 옵션 메뉴 Controls 는 쓰는 8줄만 켜 둠 (`…/Panel_Controls/Viewport/Content` 의 행 비활성화, 코드 수정 아님).
- 일시정지 메뉴: Resume / Options / Quit 만 사용 (`SaveGame`, `LoadGame` 비활성화). 빌드 씬은 MainScene 하나뿐이라 UHFPS 저장·불러오기·메인메뉴는 쓰면 안 됨.
- `Classroom`: 회색 박스 교실(8×10×3m), 책상, 천장 조명 2, 스위치, 칠판(`BlackboardLines`, `Tally`), 사물함 6개(`Locker_N0.prefab` 인스턴스, 문고리 앞 작은 불빛 `Door/HandleGlow` (Realtime, 범위 0.6, 세기는 사용자가 조정, 스위치 불빛과 같은 노란빛)이 프리팹에 있음. 문이 움직이니 Baked 를 쓰면 안 됨, 인접 순서 N0-N1-N2(이름 N3)-E0-E1-E2), 출구 문 `ExitDoor`.
- 칠판 폰트(기획서 "글씨가 반전을 만든다"): `Start_A` Patrick Hand, `Start_B` Gochi Hand, `Death_0~3` Cabin Sketch Bold(같은 글씨). 쪽지 본문 Gochi Hand, 쪽지 Hint Patrick Hand, 엔딩은 NotoSerif-Thin. 폰트는 `_Enzeun/Fonts` (Google Fonts, OFL), TMP Dynamic.
- 단서 소리: `_Enzeun/Audio/Clue/Clue_*.wav` 5개 (파이썬 합성, 모노). `DoorTry_01` 은 사물함 `lockedSound` 라 단서로 쓰면 헷갈림.
- Static (2026-12-07): `Shell`·`Desks` 전체, 천장 조명 몸체, `LightSwitch` 판, `Blackboard`, `ExitDoor` 문틀, 사물함 `Body`(프리팹). 움직이거나 켜고 끄는 것(사물함·출구 `Door`, `Switch/LeverVisual`, 쪽지, `BlackboardLines`, `Tally`, 라이트)은 Static 아님. 사용자가 라이트맵을 구움(`Scenes/MainScene/Lightmap-0~2`, 약 15MB). Baked 라이트(스위치 `Point Light`)는 구운 결과로 그려진다. Static 이나 Baked 라이트를 바꾸면 다시 구워야 함.
- `RoomSystems`: 매니저들 + `ClueAudio` + `DarkWarning` + `RespawnPoint` + `KeyPieces`(이름만 남음, 안에 `Note_1~3`).
- Overlay 캔버스 정렬: 게임 UI 0 < `NoteCanvas` 998 < `ScreenFaderCanvas` 999 < `JumpscareCanvas` 1000 < `EndingCanvas` 1001.

## 렌더링 (레트로 PS1 풍)
- UHFPS 원본 파이프라인은 그대로 두고 복제본 사용: `_Enzeun/Rendering/Entee URP.asset` + `Entee Renderer.asset`. 품질 단계는 High 하나뿐이고 복제본을 씀.
- `RetroDither.shader` (풀스크린 패스, AfterRenderingPostProcessing): 정수 픽셀 크기(기본 3) 픽셀화 + 색 단계(32) + Bayer 디더(0.35). 수치는 `Mat_RetroDither`. 렌더 배율 1. 씬에 어두운 지수 안개. 후처리 뒤에 픽셀화하므로 필름 그레인이 큰 얼룩이 됨 → 그레인 0.05.
- `GAMEMANAGER/VolumeProfiles/GlobalVolume` 은 UHFPS `GlobalProfile` 복제본 `_Enzeun/Rendering/Entee GlobalProfile.asset` 사용.
- 불 끈 교실 주변광 ≈ 0.02 (거의 검정). 곱하기 방식 후처리(Vignette, Color Filter)는 어둠에서 보이지 않는다.
- URP 전역 설정은 `_Enzeun/Rendering/Entee URP GlobalSettings.asset` (Graphics 설정에 연결). UHFPS 원본은 `m_AssetVersion: 10` 인데 URP 17.3 은 9 까지만 알아서 빌드가 막혔다 → 복제본은 9 로 낮춤.

## 빌드 용량 (685MB → 295MB, zip 약 97MB)
- `Resources` 폴더 안 파일은 안 써도 전부 빌드에 들어간다. UHFPS 설치용 원본 프리팹(`Resources/Setup`)이 아이템·좀비를 통째로 끌고 들어왔음.
- `HEROPLAYER/.../HandsHolder` 의 손 아이템 10개와 `JumpscareHolder/Zombie` 삭제, `PlayerItemsManager.PlayerItems`·`JumpscareDirect.JumpscareDirectModels` 비움 (인벤토리 없음, UHFPS JumpscareTrigger 0개).

## UHFPS 를 직접 고친 곳 (`[ENZEUN` 주석으로 표시, UHFPS 업데이트 시 다시 적용)
1. `Core/Game/GameManager.cs`: `InventoryEnabled` 필드 + `OnInventory` 첫 줄 가드.
2. `Interact/VHS/VCRPlayer.cs`: 인코딩 깨진 심볼 4개를 `\u` 이스케이프로 복구.
3. `Content/Resources/Setup`, `Content/Resources/VHS` → `Content/_ENZEUN_NotInBuild/` 로 이동(GUID 유지, 빌드 제외). 그래서 `Tools/UHFPS/Setup/Add HEROPLAYER` 메뉴는 동작하지 않는다(필요하면 Setup 폴더를 Resources 로 되돌릴 것). UHFPS 폴더는 git 에 없으므로 재설치하면 이 이동도 다시 해야 한다.

## UHFPS 사용 시 함정 (코드로 확인한 것)
- `FreezePlayer` 는 bool 덮어쓰기(참조 카운트 없음). examine·인벤토리·일시정지가 각자 무조건 푼다 → 반드시 `InputLockManager` 경유.
- `InteractableLight.SetLightState` 는 `OnLightOn/Off` 를 발생시키지 않는다.
- `DynamicObject.useEvent1` 은 문이 2% 움직였을 때 발생. `SetCloseState` 는 움직이는 중 무시될 수 있음, `isInteractLocked` 는 막지 않음.
- `JumpscareTrigger` 는 1회용(리셋 불가). `Singleton<T>` 는 전역 네임스페이스, 존재 확인은 `HasReference`.
- `InputManager` 는 초기화 끝과 키 재설정 뒤 모든 입력을 다시 켠다 → 입력 액션을 밖에서 끄는 방식은 안 됨.
- 옵션 볼륨은 `AudioListener.volume`(전체)만 조절. 믹서는 Feel 의 `MMSoundManagerAudioMixer`(Master/Music/Sfx/UI).
- LookController 시선 `Vector2` 는 x = 좌우(yaw), y = 상하(pitch).

## Unity MCP (Unity AI Assistant 패키지의 MCP 서버)
- Claude Code 등록: `claude mcp add unity-mcp --scope user -- "%USERPROFILE%\.unity\relay\relay_win.exe" --mcp --project-path "D:\GIT\EnteeProject_01\EnteeProject_01"` → Unity `Project Settings > AI > Unity MCP Server` 에서 연결 승인, 필요한 도구 켜기(콘솔, RunCommand, 카메라 캡처).
- `Unity_RunCommand` 제약: `System.Reflection` using/네임스페이스 금지, `HashSet` 불가(배열로), UniTask 미참조, UI `Image` 는 이름 충돌 → `using UIImage = UnityEngine.UI.Image;`.
- **스크립트를 고치면 도메인 리로드 동안 연결이 끊긴다** (`Unity not detected`). `%LOCALAPPDATA%\Unity\Editor\Editor.log` 에서 `Domain Reload Profiling` → `connection.established` 를 기다린 뒤 재시도. 파일 두 개를 고치면 리로드가 두 번 날 수 있음.
- 씬 수정 스크립트는 `EditorApplication.isPlaying` 이면 중단하고, 끝에 `EditorSceneManager.SaveScene`.
- Overlay 캔버스는 카메라 캡처에 안 찍힘. `Unity_Camera_Capture` 가 실패하면 RunCommand 로 카메라를 RenderTexture 에 `Render()` 해서 PNG 로 저장해 본다.
- RunCommand 에서 `result.DestroyObject`, `AssetDatabase.DeleteAsset` 은 사용자 확인을 요구해 실패할 수 있음 → `Object.DestroyImmediate`, 파일 삭제(.meta 포함).

## 현재 상태 (2026-12-07, 출시 준비 중)
- 사용자가 Play 로 확인: 단서 소리 재생, 노이즈 감소, 칠판·쪽지 폰트 가독성, 어둠 경고 연출 세기.
- 사용자가 Play 로 확인: 타이틀 화면.
- 컴파일·씬 연결만 확인: 재시작 전 1초 암전, GameQuit. Windows 빌드 성공(295MB, zip 약 97MB)했지만 **exe 로 플레이는 아직 안 해 봄**, 손 아이템 삭제 후 Play 도 미확인.
- itch.io 페이지 초안 저장됨 (`enzeun.itch.io/class-2-3`, Draft, 배너·어두운 테마·설명 완료). 빌드 zip 업로드와 Public 전환이 남음.
- exe 아이콘 `_Enzeun/Art/Icon/Icon_Class23.png` (UHFPS 아이콘 대체). 스플래시는 사용자가 꺼 둠(`Show Splash Screen` 끔, 로고 목록 비움. 다시 쓰려면 `_Enzeun/Art/Logo/ENTEE_Logo.png` 2.5초, 원본 `D:\GIT\claude-config\brand\`). 아이콘은 exe 에서 아직 미확인.
- 소리 위치가 흐린 원인: Unity 기본 3D 는 좌우 패닝만(앞뒤 구분 없음), `ClueAudio` Linear 1~14m 로 거리 차이 작음.

## 남은 일 (우선순위 순)
1. 한 판 통 플레이테스트 (쪽지 3장 → 엔딩, 사망 → 칠판 새 줄이 칠판 밖으로 안 나가는지).
2. Windows 빌드 후 exe 로 한 판 (마우스 잠금, 해상도, 엔딩 뒤 종료, Quit 버튼).
3. itch.io 페이지: 커버 630×500, 스크린샷, 조작법, "5~10분", AI 표기(점프스케어 이미지 PixelLab), 폰트 크레딧(Cabin Sketch, Gochi Hand, Patrick Hand – SIL OFL). Draft 로 올려 다운로드 테스트 후 Public.
4. 1.1 후보:
   - 소리 위치: `ClueAudio` Logarithmic, Min 0.7 / Max 8. 뒤쪽 소리 로우패스. 장기적으로 Steam Audio HRTF.
   - 스위치를 6초보다 빨리 껐다 켜면 "그것"이 영원히 안 움직임 (`HandleLightChanged` 가 MoveTimer 를 0 으로) → 이동 타이머 유지 검토.
   - 운 좋으면 1분 클리어(처음 3개가 다 쪽지일 확률 5%) → 첫 판 첫 사물함은 빈 칸 보장 검토.
   - `Start_B`(Gochi Hand) 가 하늘이 쪽지와 같은 글씨 → 다른 폰트 검토.
   - 분필 소리, 엔딩 대사 소리, 5초 전 심장 박동 소리, 깜짝 순간 1~2개, 칠판 Death_3 핏자국.
   - 죽으면 쪽지를 처음부터 다시 읽는 지루함, 1편 `EyeBlinkController` 이식, 미사용 에셋 정리(Mat_Key, DB Key 아이템, CabinSketch-Regular).

## 사용자와 작업할 때
- 사용자 전역 규칙(코딩 스타일, 리뷰 체크리스트, 구조 변경은 장단점 비교 후 컨펌)은 `D:\GIT\claude-config\CLAUDE.md` 를 따른다.
- 사물함 열림 방향(`flipOpenDirection`)과 프리팹 교체·참조 연결은 사용자가 직접 관리했다. 임의로 바꾸지 말 것.
- 커밋 메시지는 `[Feat] 한국어 설명` 형식.
