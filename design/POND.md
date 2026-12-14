# 물방울 연못

Unity 버전의 배경 [Pond.png](../unity/Assets/PopGrid/Resources/Pond/Pond.png)와 안내 캐릭터 [Frog.png](../unity/Assets/PopGrid/Resources/Pond/Frog.png)는 내장 imagegen으로 생성했다. 개구리는 투명 배경이다. 나머지 아이콘은 벡터 도형으로 제작했으며 물방울의 표정과 받침, 빛, 물결은 셰이더에서 그린다.

## 배경 프롬프트

> Create a polished mobile casual puzzle GAME BACKGROUND illustration, vertical 9:16, full bleed. Sunlit dreamy woodland lily pond seen from a high angle above, edge-to-edge beautiful turquoise teal water with subtle soft painted dappled sunlight and scattered tiny white diamond glints, very soft curving caustic patterns, becoming deeper lagoon turquoise toward bottom. Cheerful saturated lime leaves, little round lily pads, a few bright pink blooming lotuses with yellow centers, small clusters of rushes and smooth round rocks, tiny white daisies only framing the extreme corners, organically irregular border, especially lower corners, some leafy branches entering from the top corners. A distant soft sunlit shoreline at very top. The middle 80 percent is quiet, open, empty turquoise water, no props. Beautiful premium hand painted 2.5D cartoon game art, soft gradients with bold simplified rounded forms, little rim lights, atmospheric depth, tranquil, whimsical and bright, professional and richly colored. NO text, no game board, no UI, no characters, no animals, no symbols, no waterfall, no horizon or sky.

## 안내 캐릭터 프롬프트

> One single isolated cute baby frog mascot sprite for a premium casual mobile puzzle game, transparent background. Full body, seated on a simple single green lily pad, front view just turned a little bit to the right, one hand waving with three little rounded toes. Oversized round lime green head with two big protruding round eyes on top, sparkling near-black eyes with big white highlights, open smiling delighted mouth with tiny pink tongue and warm coral circular blush, cream yellow belly, tiny squat body. A small white daisy with a yellow middle tucked next to one eye. Big recognisable iconic silhouette. Adorable, friendly, polished modern 2.5D cartoon game illustration, soft dimensional colorful gradients, glossy sunlight from upper left, subtle dark green colored contour, very simple bold forms, chubby toy proportions, beautifully appealing at small icon sizes. Fill square canvas with this single centered mascot, keep whole silhouette and leaf inside the frame. No scenery, NO text, no other elements, no drop shadow or sticker border, no water.

## 화면에서 지켜야 할 점

- 물방울의 눈과 입, 크기, 오른쪽 아래의 숫자로 값을 표시한다. 0은 작은 홈으로 남긴다. 설정에서 숫자를 숨겨도 얼음 결정과 구출용 별은 유지한다.
- 금색 칸은 구출 목표, 주황 테두리는 힌트다. 누르는 동안은 더해지는 값이 표시되며 터질 곳은 주황, 커질 곳은 파랑이 된다. 미리보기는 판을 바꾸지 않는다.
- 물결과 파편은 한 번의 탭에 대한 반응이다. 터진 칸에서 다른 칸으로 물이 흘러가는 연출은 연쇄 규칙처럼 보일 수 있어 쓰지 않는다.
- 힌트의 좌표는 왼쪽 위부터 열 A~E, 행 1~5다. 현재 칸과 전체 순서를 함께 표시한다.
- 별 기준, 레벨, 대전 판정은 [확정 명세](RULES.md)와 Core 구현이 기준이다.
