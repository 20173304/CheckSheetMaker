# CheckSheet Maker 소스 안내

처음에는 [Program.cs](CheckSheetMaker/Program.cs)에서 시작해 [MainForm.cs](CheckSheetMaker/MainForm.cs)의 생성자와 `ConnectEvents`를 읽으면 됩니다. 이름이 MainForm으로 시작하는 파일 세 개는 모두 같은 창의 코드입니다. Visual Studio에서 메서드 이름에 커서를 두고 F12를 누르면 구현으로 이동합니다.

## 파일을 선택하고 저장하기까지

1. `SelectionChanged`에서 첫 선택과 폴더 변경은 자동 분석합니다. 체크박스나 분석 대상만 변경한 경우 기존 결과를 유지하고 새 분석 전까지 저장을 막습니다.
2. `AnalyzeAsync`에서 [Log.cs](CheckSheetMaker/Log.cs)의 `ReadMany`를 호출합니다. 파일별로 `Parse`가 시간 헤더와 XML을 구분하고 `ReadMessageFields`가 태그 값을 추출합니다. 여러 파일은 `SortByTime`에서 합친 결과를 정렬합니다.
3. [Scenarios.cs](CheckSheetMaker/Scenarios.cs)의 `ApplyRules`가 메시지명별 분류를 붙입니다. 설정은 사용자별 %LOCALAPPDATA%\CheckSheetMaker\scenarios.txt에 저장합니다.
4. `UpdateRows`가 전체 결과인 `log.Rows`에서 제외한 이름을 걸러 `visibleRows`를 만듭니다. 표와 엑셀 모두 이 목록을 사용합니다.
5. `SaveWorkbookAsync` → [Excel.cs](CheckSheetMaker/Excel.cs)의 `Save` → `WriteSheet` 순으로 저장합니다. [FileWriter.cs](CheckSheetMaker/FileWriter.cs)가 임시 파일 작성을 마친 후 대상 파일을 교체합니다.

## 수정할 위치

| 바꿀 항목 | 소스와 찾을 이름 |
|---|---|
| 시작 문구와 버튼 배치 | [MainForm.Layout.cs](CheckSheetMaker/MainForm.Layout.cs)의 Welcome, BuildToolbar, BuildSidebar |
| 표의 열 너비와 우클릭 메뉴 | [MainForm.Results.cs](CheckSheetMaker/MainForm.Results.cs)의 ConfigureResults, InstallMenu |
| 색상과 공통 표 서식 | [Theme.cs](CheckSheetMaker/Theme.cs) |
| 파일 선택 창과 체크 목록 | [ExplorerFolderDialog.cs](CheckSheetMaker/ExplorerFolderDialog.cs), [LogPicker.cs](CheckSheetMaker/LogPicker.cs) |
| 시간 형식, 송수신 방향, MES 치환 | [Log.cs](CheckSheetMaker/Log.cs)의 Clock, Timestamp, Direction, SubjectName |
| 시나리오 직접 입력과 일괄 편집 | [QuickEditor.cs](CheckSheetMaker/QuickEditor.cs), [ScenarioEditor.cs](CheckSheetMaker/ScenarioEditor.cs) |
| 엑셀 열 순서, 너비, 병합, FAIL 강조 | [Excel.cs](CheckSheetMaker/Excel.cs)의 Headers, ColumnWidths, WriteSheet, GetStyle |
| 엑셀 내부 XML과 색상 | [Excel.Package.cs](CheckSheetMaker/Excel.Package.cs)의 WriteWorkbookParts |

열 순서를 바꿀 때는 Headers, ColumnWidths, WriteSheet의 행 값 순서, 0부터 시작하는 열 번호 상수, B열 병합 범위와 필터 범위를 함께 확인하세요. 화면은 Headers의 열 이름으로 값을 찾습니다.

## 변경 후 빠른 확인

Visual Studio에서 CheckSheetMaker.sln을 열고 Debug와 Release를 빌드합니다. 새 .cs 파일을 추가하면 CheckSheetMaker.csproj의 Compile 목록도 확인하세요.

TC_Mixed_A.log와 TC_Mixed_B.log를 함께 선택합니다. 제외 항목이 없을 때 전체 8건, MES 4건, EES 4건입니다. 전체 결과는 B와 A가 번갈아 나타나며 마지막 행의 검증결과가 FAIL입니다. 앞의 두 메시지에 같은 시나리오를 지정하면 엑셀에서 B2와 B3만 한 구간으로 병합되는지 확인할 수 있습니다.
