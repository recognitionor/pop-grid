# 마스코트: 쌀크림 아홀로틀 (2026-12-15 사용자 확정)

- 확정 그림: `rice-cream.png` (1254×1254, 투명 배경). Codex가 OpenAI 내장 imagegen으로 그림.
- 뿌리: `a7-base.png` = Antigravity 나노바나나가 그린 "물빛 장난꾸러기 아홀로틀"(후보 A7). 사용자가 이 캐릭터를 고른 뒤 "색을 중성적으로" 요청 → 색 변형 12개 중 쌀크림(C5) 선택.
- 색: 쌀크림색 몸과 연한 버터색 배에 산호색 아가미와 감귤색 볼을 더했다.
- 생성 프롬프트:

> Use case: identity-preserve. Image 1 (base.png) is the edit target. Recolor this exact cheerful axolotl mascot for a pond puzzle game. Keep the drawing and pose as closely aligned to the original as possible. Change only the palette and remove the background and floor shadow. Warm nearly white rice cream skin with light biscuit shadows, pale butter-yellow belly, vibrant red-orange coral gills, mandarin blush, translucent warm champagne fin, dark cocoa outlines. Apply skin color consistently to head, arms, hands, torso, legs, feet and tail core. Gender-neutral palette readable against teal water. Preserve the original glossy softly shaded 2.5D cartoon finish, rounded colored outlines, big round tilted head, huge sparkling dark brown eyes with cream whites, tiny nostrils, open laughing mouth and tongue, cheek ovals, exactly three smooth curved external gills on each side, chubby body, long finned tail curving to viewer's left, waving hand on viewer's left, one sparkling aqua water droplet on the open palm on viewer's right and the same lifted foot. One centered full-body cutout on a square transparent canvas with clear margins all around. No cropping, redesign, accessories, lettering, scenery, backdrop, floor, shadow or sticker border.

## 경과 (다음 작업자가 같은 실수를 하지 않도록)
1. 원래 마스코트는 개구리 (`unity/Assets/PopGrid/Resources/Pond/Frog.png`, Codex imagegen). 사용자: "덜 유아스럽게", 아홀로틀 등 다른 연못 동물도 가능.
2. Antigravity 1차 8장 → **사실적인 동물화라 전부 폐기** ("너무 별로"). 교훈: 기존 캐릭터 그림을 참고 이미지로 주고 화풍을 글로 못 박아야 함.
3. 기존 화풍 유지 변형 18장 (Codex 10 + Antigravity 8) → 사용자가 A7 선택.
4. A7 색 변형 12장 (Codex 6 + Antigravity 6) → **쌀크림 확정**.
- 후보 원본은 `design/frog-candidates/`에 있지만 용량(36MB) 때문에 저장소에는 넣지 않음.

## 아직 안 한 것
- **게임에는 아직 개구리가 들어 있음.** 쌀크림으로 교체하지 않았음 (사용자가 교체 시점을 정하지 않음).
- 움직이게 하기: 사용자는 Spine을 원함. 계획은 저장소 루트 CLAUDE.md의 "마스코트·Spine" 참고.
