#!/usr/bin/env bash
# Detects the stack of a project from its manifests and config files.
# Usage: detect-stack.sh [project-dir]
# Prints one tag per line (e.g. role:frontend, react, supabase), sorted and unique.
# Tags are matched against .claude/skills/add-skills/catalog.md.

root="${1:-${CLAUDE_PROJECT_DIR:-$PWD}}"
cd "$root" || exit 1

tags=()
add() { tags+=("$@"); }

# Manifests up to 4 levels deep, skipping dependency and build folders.
files=$(find . -maxdepth 4 \( -name node_modules -o -name .git -o -name dist -o -name build \
  -o -name .next -o -name .venv -o -name venv -o -name vendor -o -name target -o -name .claude \) -prune -o -type f \( \
  -name package.json -o -name pyproject.toml -o -name 'requirements*.txt' -o -name go.mod -o -name Cargo.toml \
  -o -name '*.csproj' -o -name pom.xml -o -name 'build.gradle*' -o -name composer.json -o -name Gemfile \
  -o -name 'wrangler.toml' -o -name 'wrangler.json*' -o -name vercel.json -o -name 'next.config.*' \
  -o -name Dockerfile -o -name 'docker-compose*.yml' -o -name 'compose*.yml' -o -name config.toml \
  -o -name schema.prisma -o -name 'playwright.config.*' -o -name pubspec.yaml -o -name index.html \
  -o -name project.pbxproj \
  \) -print 2>/dev/null)

has_file() { echo "$files" | grep -Eq "$1"; }

# JavaScript and TypeScript dependencies.
pkgs=$(echo "$files" | grep -E '/package\.json$')
if [ -n "$pkgs" ]; then
  add node
  deps=$(cat $pkgs 2>/dev/null | grep -oE '"(@?[a-z0-9./_-]+)"[[:space:]]*:' | sed -e 's/"//g' -e 's/[[:space:]]*:$//' | sort -u)
  dep() { echo "$deps" | grep -Eqx "$1"; }
  dep 'typescript' && add typescript
  dep 'react|react-dom' && add react role:frontend
  dep 'next' && add next react role:frontend
  dep 'vue|nuxt' && add vue role:frontend
  dep 'svelte|@sveltejs/kit' && add svelte role:frontend
  dep 'astro' && add astro role:frontend
  dep '@angular/core' && add angular role:frontend
  dep 'solid-js' && add solid role:frontend
  dep 'tailwindcss' && add tailwind
  dep 'three|@react-three/fiber' && add three
  dep 'gsap' && add gsap
  dep 'react-native' && add react-native role:mobile
  dep 'expo' && add expo react-native role:mobile
  dep 'electron' && add electron role:desktop
  dep 'express|fastify|@nestjs/core|hono|koa|@hapi/hapi|elysia' && add role:backend
  dep '@supabase/supabase-js|@supabase/ssr' && add supabase
  dep 'prisma|@prisma/client' && add prisma
  dep 'drizzle-orm' && add drizzle
  dep 'pg|postgres|@neondatabase/serverless' && add postgres
  dep 'stripe|@stripe/stripe-js' && add stripe
  dep 'better-auth' && add better-auth
  dep '@playwright/test|playwright' && add playwright
  dep 'wrangler|@cloudflare/workers-types' && add cloudflare
  dep '@modelcontextprotocol/sdk' && add mcp
  dep '@anthropic-ai/sdk|@anthropic-ai/claude-agent-sdk' && add claude-api
  dep 'vercel|@vercel/analytics|@vercel/functions' && add vercel
fi

# Python.
py=$(echo "$files" | grep -E '/(pyproject\.toml|requirements[^/]*\.txt)$')
if [ -n "$py" ]; then
  add python
  pydeps=$(cat $py 2>/dev/null | tr 'A-Z' 'a-z')
  echo "$pydeps" | grep -Eq '(^|[^a-z])(fastapi|django|flask|litestar|starlette)' && add role:backend
  echo "$pydeps" | grep -Eq '(^|[^a-z])(psycopg|asyncpg|sqlalchemy)' && add postgres
  echo "$pydeps" | grep -Eq '(^|[^a-z])supabase' && add supabase
  echo "$pydeps" | grep -Eq '(^|[^a-z])stripe' && add stripe
  echo "$pydeps" | grep -Eq '(^|[^a-z])anthropic' && add claude-api
  echo "$pydeps" | grep -Eq '(^|[^a-z])mcp' && add mcp
fi

# Other languages and platforms.
has_file '/go\.mod$' && add go role:backend
has_file '/Cargo\.toml$' && add rust
has_file '\.csproj$' && add dotnet
has_file '/(pom\.xml|build\.gradle[^/]*)$' && add java
has_file '/composer\.json$' && add php
has_file '/Gemfile$' && add ruby
has_file '/pubspec\.yaml$' && add flutter role:mobile
has_file '\.xcodeproj/project\.pbxproj$' && add swift role:mobile
has_file '/wrangler\.(toml|json[c]?)$' && add cloudflare
has_file '/vercel\.json$' && add vercel
has_file '/next\.config\.' && add next react role:frontend
has_file '/schema\.prisma$' && add prisma
has_file '/playwright\.config\.' && add playwright
has_file '/(Dockerfile|docker-compose[^/]*\.yml|compose[^/]*\.yml)$' && add docker
[ -f supabase/config.toml ] && add supabase postgres
# Static web without a JS toolchain.
[ -z "$pkgs" ] && has_file '/index\.html$' && add role:frontend

# Supabase is a backend even without a server framework.
printf '%s\n' "${tags[@]}" | grep -qx supabase && add role:backend

# Monorepo hints: several package manifests or a workspace config.
[ "$(echo "$pkgs" | grep -c .)" -gt 1 ] && add hint:monorepo
[ -f pnpm-workspace.yaml ] || [ -f turbo.json ] || [ -f nx.json ] || [ -f lerna.json ] && add hint:monorepo

printf '%s\n' "${tags[@]}" | grep -v '^$' | sort -u