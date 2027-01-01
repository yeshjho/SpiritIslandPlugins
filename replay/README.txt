정령섬 게임 기록과 리플레이 (Spirit Island Replay 1.0.1)

끝까지 한 판을 메인 메뉴의 목록에서 골라 결과 화면을 다시 열고, 게임 화면에서 처음부터 다시 볼 수 있습니다.
한글 패치가 있으면 한국어로, 없으면 영어로 나옵니다. (There is a short manual in English at the end.)

[설치] 게임을 끄고 zip을 게임 폴더에 풉니다. BepInEx 5가 있어야 합니다.
       BepInEx\plugins\SpiritIslandReplay 안에 SpiritIslandReplay.dll과 rules 폴더가 생기면 됩니다.
[업데이트] 새 버전이 나오면 게임을 켤 때 설치할지 물어봅니다. 끄려면 BepInEx\patchers\SpiritIslandKoUpdater.dll을 지웁니다.
[제거] BepInEx\plugins\SpiritIslandReplay 폴더를 지웁니다.

[목록] 메인 메뉴에서 통계 오른쪽 산지에 '게임 기록' 탐험가가 있습니다. 그 대지를 누르면 끝까지 한 판이 새것부터 나옵니다.
       게임이 원래 남기는 기록 파일(EndGame-*.dat)을 읽는 것이라, 플러그인을 넣기 전에 한 판도 나옵니다.
       중간에 그만둔 판은 게임이 기록을 남기지 않아서 없습니다.
       위쪽의 드롭다운으로 골라 볼 수 있습니다: 승패, 정령, 적대국, 적대국 레벨, 시나리오, 난이도, 정령 수, 싱글/멀티.
[삼각형 느낌표] 리플레이에 문제가 있는 판에 뜹니다. 마우스를 올리면 이유가 나옵니다. 결과 화면의 '리플레이' 버튼에도 같은 표시가 붙습니다.
       빨강: 재생할 수 없습니다. 노랑: 재생할 수 있지만 실제와 다른 데가 있을 수 있습니다. 표시가 없으면 그대로 재생됩니다.
[결과] 칸을 누르면 그 판의 결과 화면이 다시 열립니다. '메뉴'를 누르면 목록으로 돌아옵니다.
       이어서 한 판이면 '웨이브 결과'로 앞 웨이브의 결과를 볼 수 있습니다.
[리플레이] 결과 화면에서 '리플레이'를 누릅니다. 목록에서 연 결과 화면에도 있고, 판이 막 끝난 다음의 결과 화면에도 있습니다.
       처음 여는 판은 기록에서 선택을 되짚느라 몇 초 (여럿이 오래 한 판은 10초 남짓) 걸립니다. 다음부터는 바로 열립니다.
       기록과 맞는 길을 오래 찾지 못하면 '여기까지 재생' 버튼이 나옵니다. 누르면 그때까지 되짚은 데까지만 재생합니다.

리플레이 화면
[패널] 윗줄: 턴 번호를 누르면 그 턴의 처음으로 갑니다. '속도'는 누를 때마다 보통, 빠르게, 연출 없이, 느리게로 바뀝니다.
             말풍선은 '지금까지의 이야기'를 끄고 켭니다. 벌레는 제보 창을 엽니다. 오른쪽 끝의 -와 +는 패널을 접고 폅니다.
       아랫줄: 이전 턴, 이전 페이즈, 이전 액션, 멈춤과 재생, 다음 액션, 다음 페이즈, 다음 턴.
               페이즈 버튼에는 누르면 갈 페이즈의 이름이 적혀 있습니다.
       아무 데나 잡고 끌면 옮겨집니다. 옮긴 자리, 접은 것, 이야기를 끈 것은 게임을 끌 때까지 그대로입니다.
[이야기] 무슨 일이 일어날 때마다 '지금까지의 이야기'의 글이 오른쪽에 한 줄씩 올라옵니다. 이것도 끌어서 옮길 수 있습니다.
[액션] 성장 하나, 카드 한 장 내기, 능력 하나처럼 플레이어가 한 번 하는 일입니다. 그 일로 이어진 선택까지 한 액션입니다.
       멈춘 채로 '다음 액션'을 누르면 그 액션 하나만 보여 주고 다시 멈춥니다.
       액션이 나오는 동안 '다음 액션'을 누르면 남은 부분을 건너뛰고, '이전 액션'을 누르면 그 액션의 처음으로 갑니다.
[페이즈] 멈춘 채로 페이즈나 턴을 옮기면 그 페이즈의 맨 처음에 멈춰 있습니다. 재생이나 '다음 액션'을 누르면 거기서부터 이어집니다.
[능력 카드] 여러 정령이 동시에 카드를 고르면 창 하나에 정령마다 탭이 생깁니다. 카드를 고를 차례가 된 정령의 탭이 앞으로 옵니다.
[속도] 화살표와 카드의 움직임은 게임 설정의 애니메이션 속도도 따릅니다. '속도' 버튼은 거기에 더해서 리플레이만 빠르거나 느리게 합니다.
[나가기] Esc를 눌러 메뉴를 열고 '나가기'를 누릅니다. 결과 화면으로 돌아갑니다. 메뉴가 열려 있는 동안에는 리플레이도 기다립니다.

[제보] 실제와 다르게 재생되거나 오류가 나면 패널의 벌레 버튼이나 F9 키를 눌러 알려 주세요. 재생 중에 Esc를 누르면 나오는 메뉴에도 '리플레이 제보'가 있습니다.
       '리플레이 파일 포함하기'를 켜 두면 그 판의 기록이 함께 갑니다. 그 판을 똑같이 돌려 볼 수 있어서 고치는 데 큰 도움이 됩니다.
       기록에 든 닉네임과 스팀 계정 번호는 지우고 보냅니다. 제보는 비공개로 등록됩니다.

[알아 둘 것]
- 게임의 기록 파일은 읽기만 합니다. 결과 화면을 다시 열거나 리플레이를 보아도 저장된 판, 게임 기록, 통계, 도전 과제가 바뀌지 않습니다.
  스팀 녹화 표시와 디스코드 상태에도 올라가지 않습니다.
- 목록에 보일 내용과 되짚은 선택은 플러그인 폴더의 cache에 저장해 둡니다. 최근에 본 것부터 30판, 150MB까지만 남깁니다. cache는 지워도 됩니다.
- 지금 설치된 버전에서 한 판은 언제나 볼 수 있습니다. 옛 버전에서 한 판은 2024년 7월 22일에 나온 버전부터 볼 수 있습니다.
  게임이 업데이트되면, 옛 버전에서 한 판은 이 플러그인도 업데이트해야 다시 볼 수 있습니다. 그동안은 빨간 표시가 뜹니다.
- 옛 버전에서 한 판도 지금 게임의 화면으로 보여 줍니다. 그동안 규칙이 바뀐 자리에서는 화면이 잠깐 끊기면서 그 판의 상태로 맞춰지고 이어집니다.
- '보이지 않는 길을 찾는 자'가 '길을 열다'로 어느 대지를 이었는지는 게임 기록에 남지 않습니다. 그 뒤에 일어난 일로 알아내지만,
  이은 것이 아무 데도 쓰이지 않았으면 알 수 없어서 실제와 다르게 보일 수 있습니다. 그래서 이 정령이 있는 판에는 노란 표시가 뜹니다.
- 멀티플레이로 한 판은 방에서 나온 다음에 목록에서 엽니다.
- 두 번째 웨이브로 이어진 판에는 '리플레이' 버튼이 없습니다.
- 튜토리얼은 리플레이를 지원하지 않습니다. 그래서 빨간 표시가 뜹니다.


[English]
Pick a finished game from the list in the main menu, open its result screen again, and watch the game from its beginning on the game's own screen.
Games that were played before the plugin was installed are there, too. The plugin speaks English when the Korean patch is not installed.
- Install: close the game and unzip into the game folder. BepInEx 5 is needed. To remove it, delete BepInEx\plugins\SpiritIslandReplay.
- List: the explorer 'Game History' is on the mountain to the right of the statistics. Click a game for its result screen, and there 'Replay'.
- Signs: yellow means that the replay may differ from the real game, red that it cannot be replayed. Point at a sign to see why.
- The first time, the game has to be reconstructed from its record, which takes some seconds. If it gets stuck, 'Play up to here' plays what there is.
- Panel: the numbers go to a turn. Below are the previous turn, phase and action, pause, and the next action, phase and turn. Drag it anywhere.
- Leave: press Esc, then 'Leave Replay'.
- Report: click the beetle on the panel or press F9. The replay file helps a lot. The names and Steam numbers of the players are taken out of it.
- Games of older versions can be watched if they were played on July 22, 2024 or later. After an update of the game they need an update of this plugin.
- The tutorial and games with a second wave cannot be replayed.
