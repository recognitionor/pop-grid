#!/bin/bash
# 터지는 격자: GitHub 공개 저장소 업로드 + Cloudflare Pages 배포
# 사용법: 터미널에서  bash ~/workspace-web/pop-grid/deploy.sh
set -e
cd "$(dirname "$0")"
NAME="pop-grid"

echo "▶ 1/3 도구 확인"
command -v git >/dev/null || { echo "git이 없어요."; exit 1; }
command -v gh  >/dev/null || { echo "GitHub CLI(gh)가 없어요. 'brew install gh' 후 'gh auth login'을 먼저 해 주세요."; exit 1; }
command -v npx >/dev/null || { echo "Node.js(npx)가 없어요."; exit 1; }
gh auth status >/dev/null 2>&1 || { echo "GitHub 로그인이 필요해요: gh auth login"; exit 1; }

echo "▶ 2/3 GitHub 공개 저장소에 올리기"
if [ ! -d .git ]; then git init -b main >/dev/null; fi
git add -A
git commit -q \
  -m "터지는 격자 프로토타입: 판 비우기(★ 미션 포함) + 2인 대전" \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>" \
  -m "Claude-Session: https://claude.ai/code/session_01G4hWyiLpkCW7uQ9yPjJ9rR" || echo "  (새로 커밋할 변경 없음)"
if git remote get-url origin >/dev/null 2>&1; then
  git push -u origin main
else
  gh repo create "$NAME" --public --source=. --remote=origin --push \
    --description "칸을 누르면 +3/+2/+1, 3을 넘으면 터지는 격자 퍼즐 프로토타입"
fi
REPO_URL=$(gh repo view --json url -q .url)

echo "▶ 3/3 Cloudflare Pages 배포 (public 폴더만 올려요)"
npx --yes wrangler pages project create "$NAME" --production-branch main >/dev/null 2>&1 || true
npx --yes wrangler pages deploy public --project-name "$NAME" --branch main --commit-dirty=true | tee .deploy.log

echo ""
echo "✅ 완료"
echo "  GitHub : $REPO_URL"
echo "  게임   : $(grep -oE 'https://[a-zA-Z0-9.-]+\.pages\.dev' .deploy.log | tail -1)"
echo "  (고정 주소는 보통 https://$NAME.pages.dev 예요. 이름이 겹치면 Cloudflare가 다른 주소를 붙여요.)"
