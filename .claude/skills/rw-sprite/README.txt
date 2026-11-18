rw-sprite: a Claude Code skill for generating RimWorld sprites with Cloudflare Workers AI.

INSTALL (pick one)
  * For every cloud chat on a repository: put this whole "rw-sprite" folder in that
    repository at  .claude/skills/rw-sprite/  and commit it. Any Claude Code session
    that opens the repository loads the skill automatically.
  * For Claude Code on your own computer (every project): put it at
    ~/.claude/skills/rw-sprite/

TOKEN (never commit it)
  * Cloud chats: in the cloud environment's settings, add a network secret for the host
    api.cloudflare.com with your Cloudflare API token (Authorization: Bearer). Every
    session in that environment can then generate images; no file needed.
  * Or set an environment variable CLOUDFLARE_API_TOKEN.
  * Or create rw-sprite/.env with the line  CLOUDFLARE_API_TOKEN=your_token  and add
    .env to .gitignore.

The Cloudflare account ID is already set inside rw_sprite.py (ACCOUNT_ID_DEFAULT);
change it there or set CLOUDFLARE_ACCOUNT_ID if you use another account.

To change the art style, edit STYLE at the top of rw_sprite.py and the style section
at the bottom of SKILL.md.
