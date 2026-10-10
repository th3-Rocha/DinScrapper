# Jobnator

Caçador de vagas pessoal. Um servidor busca vagas no **LinkedIn, Gupy, Talent.com, Himalayas e
Jobrapido** em intervalos, classifica cada uma (idioma, remoto/híbrido/presencial, candidatos,
compatibilidade com as suas skills), filtra o que você não quer e avisa no celular.
Interface em **Português (Brasil), English e Italiano**.

```
server/                 API + buscador em ASP.NET Core 10 (produção: Heroku + Neon Postgres)
apps/mobile/            App Android (Expo) — cliente principal
apps/desktop/           App de bandeja (Electron)
apps/omarchy-plugin/    Widget da barra do Omarchy
packages/shared/        Tipos da API, cliente HTTP e traduções usados pelos apps JS
deploy/                 Script de deploy no Heroku e modelo de variáveis de produção
docs/                   Plano da reescrita e guia de deploy
```

---

## 1. Rodar tudo local com um comando (Docker)

Precisa só de Docker. Na raiz do repositório:

```bash
docker compose up --build
```

Isso sobe o Postgres e o servidor, cria o banco, aplica as migrations, cadastra uma busca e os
filtros padrão e já começa a buscar vagas.

| | |
|---|---|
| Servidor | http://localhost:5057 |
| Token da API (padrão local) | `jobnator-local-token-0123456789abcdef` |
| Página de pareamento (QR) | http://localhost:5057/pair?key=jobnator-local-token-0123456789abcdef |
| Postgres | `localhost:5433`, usuário/senha/banco `jobnator` / `jobnator` / `jobnator_local` |

Parar: `Ctrl+C` (ou `docker compose stop`). Os dados ficam no volume `jobnator-v2_pgdata`.

**Para parear o celular** (mesma rede Wi-Fi), o QR precisa levar o IP do seu computador na rede,
não `localhost`:

```bash
PUBLIC_URL=http://192.168.0.10:5057 docker compose up --build     # troque pelo seu IP (ip addr)
```

Para usar outro token: `JOBNATOR_API_TOKEN=$(openssl rand -hex 32) docker compose up --build`.

---

## 2. Rodar cada front

Antes de qualquer um deles, instale as dependências **uma vez, na raiz** (é um monorepo npm):

```bash
npm install
```

Todos os fronts pedem duas coisas ao conectar: a **URL do servidor** e o **token da API**.

- Local (Docker): `http://localhost:5057` + `jobnator-local-token-0123456789abcdef`
- Produção: `https://<app>.herokuapp.com` + o `JOBNATOR_API_TOKEN` de `deploy/.env.production`

### App do celular (`apps/mobile`)

Usar o app pronto (recomendado) — gera um APK na nuvem do Expo:

```bash
cd apps/mobile
npx eas-cli@latest login                 # uma vez
npm run build:apk                        # no fim aparece o link para baixar o APK
```

Instale o APK no celular, abra a página de pareamento no computador
(`<servidor>/pair?key=<token>`) e escaneie o QR dentro do app.

Desenvolver (hot reload):

```bash
cd apps/mobile
npx expo start                           # abra no Expo Go, ou num dev build (eas build --profile development)
```

> Push notifications só funcionam no APK (ou dev build), não no Expo Go.

### App desktop (`apps/desktop`)

```bash
npm run dev --workspace @jobnator/desktop          # abre o app em modo desenvolvimento
```

Na primeira vez, informe a URL e o token (ou cole o link `jobnator://pair?...`).

Gerar o instalador:

```bash
npm run dist:linux --workspace @jobnator/desktop   # AppImage em apps/desktop/dist/
npm run dist:win   --workspace @jobnator/desktop   # .exe
npm run dist:mac   --workspace @jobnator/desktop   # .dmg
```

### Widget do Omarchy (`apps/omarchy-plugin`)

```bash
mkdir -p ~/.config/omarchy/plugins/rocha.jobnator
cp apps/omarchy-plugin/* ~/.config/omarchy/plugins/rocha.jobnator/
omarchy plugin enable rocha.jobnator      # só na primeira vez
omarchy restart shell                     # recarrega depois de atualizar os arquivos
```

Clique no **J** da barra e informe a URL e o token. A configuração fica em
`~/.config/jobnator/settings.json`. Na lista: clique abre a vaga, botão direito marca como
candidatada, botão do meio descarta.

### Servidor sem Docker (para desenvolver)

```bash
docker compose up -d db                              # só o Postgres
cd server
dotnet run --project src/Jobnator.Api                # http://localhost:5056
```

Em modo desenvolvimento o servidor gera um token temporário e imprime o QR de pareamento no terminal.

---

## 3. Funcionalidades

- **Buscas:** várias ao mesmo tempo, cada uma com palavras-chave, local, plataformas, modelo de
  trabalho, idiomas aceitos, limite de candidatos e intervalo próprios.
- **Pausar buscas:** um botão nos ajustes para as buscas automáticas e deixa o banco dormir
  (economiza horas do Neon). "Buscar agora" continua funcionando.
- **Filtros:** descartar, ocultar ou sempre permitir vagas por empresa, título, descrição ou local
  (contém / palavra inteira / exato / regex), com teste antes de salvar. Na vaga: *bloquear empresa*
  e *bloquear palavra*.
- **Classificação:** idioma (pt/en/it), remoto/híbrido/presencial, número de candidatos, data,
  compatibilidade com as suas skills; repostagens entre plataformas são detectadas.
- **Acompanhamento:** novas → vistas → salvas → candidatadas / descartadas, com anotações.
- **Notificações:** por vaga ou resumo, filtradas por idioma, modelo de trabalho, plataforma,
  compatibilidade, candidatos e candidatura simplificada; horário silencioso; botões Salvar/Descartar;
  alerta quando uma plataforma começa a falhar.
- **Atividade:** histórico de cada busca por plataforma, vagas por dia, motivos de filtragem.
- **Segurança:** toda a API exige o token; pareamento por QR code.

## 4. Plataformas

| Plataforma | Região | Observação |
|---|---|---|
| LinkedIn | mundo todo | páginas públicas |
| Gupy | Brasil | |
| Talent.com | Itália, Brasil, Portugal, Espanha… | agregador; o site do país sai do local da busca |
| Himalayas | remoto, mundo todo | restrições de país são comparadas com o local da busca |
| Jobrapido | Itália | bloqueia IP de datacenter (Heroku); funciona rodando local |

Indeed, Subito, Monster, Glassdoor e Bakeca usam proteção anti-robô e não são suportados.
Para testar se um site responde a partir do servidor:
`GET /api/v1/diagnostics/probe?url=https://...`

## 5. Produção e testes

Deploy no Heroku + Neon: [docs/deployment.md](docs/deployment.md).
Arquitetura e decisões: [docs/REWRITE_PLAN.md](docs/REWRITE_PLAN.md).

```bash
cd server && dotnet test          # testes do servidor (os de banco precisam de Docker)
npm run typecheck                 # checagem de tipos dos apps
```
