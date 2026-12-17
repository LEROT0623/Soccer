# 3D 패널티킥 챌린지 (유니티)

## 실행 방법
1. 유니티 프로젝트(3D, Built-in 또는 URP, 2021 이상)를 연다.
2. `Assets/Scripts/PenaltyGame.cs` 파일을 프로젝트의 Assets 폴더 안에 넣는다.
3. Play 버튼을 누른다. (씬 설정, 오브젝트 연결, 태그 설정 모두 필요 없음)

## 조작
- 슛 종류 선택(직선 / 감아차기 / 아웃프런트) -> 화면 터치로 조준 -> `슛 준비` -> 게이지가 초록일 때 `지금 차기!`
- 모드: 기록 도전(7킥, 점수 + 순위표) / VS 컴퓨터(5킥씩, 서든데스)

## 튜닝 (PenaltyGame.cs)
- 골 판정이 쉬우면 `Fire()`의 `e`(오차) 값을 키우거나 바람 세기(`PenaltyBall.WindAccel`)를 올려요
- 슛 속도: `Speed[]` / 휘는 정도: `PenaltyBall.Kick()`의 `sideAccel`
- 초록 구간: `Fire()`의 `e` 계산 (58~72)
