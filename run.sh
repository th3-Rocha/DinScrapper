#!/bin/bash

# Define colors for output
GREEN='\033[0;32m'
BLUE='\033[0;34m'
NC='\033[0m' # No Color

echo -e "${BLUE}=======================================${NC}"
echo -e "${BLUE}🚀 Iniciando o Jobnator - Ambiente Dev${NC}"
echo -e "${BLUE}=======================================${NC}"

# 1. Start backend and database via docker-compose
echo -e "\n${GREEN}[1/3] Subindo Banco de Dados e Backend via Docker...${NC}"
docker-compose up -d --build

# Wait a few seconds to ensure backend is starting up
sleep 3

# 2. Check and install Desktop dependencies
echo -e "\n${GREEN}[2/3] Verificando dependências do Desktop App...${NC}"
cd desktop

if [ ! -d "node_modules" ]; then
    echo "Instalando dependências via npm (isso pode demorar um pouco na primeira vez)..."
    npm install
else
    echo "Dependências já instaladas."
fi

# 3. Start Desktop App
echo -e "\n${GREEN}[3/3] Iniciando o aplicativo Desktop...${NC}"
npm run dev

# When the user closes the desktop app (npm run dev exits), we can optionally shut down docker
echo -e "\n${BLUE}O aplicativo Desktop foi fechado.${NC}"
read -p "Deseja parar o backend e o banco de dados do Docker? (s/N) " -n 1 -r
echo
if [[ $REPLY =~ ^[Ss]$ ]]
then
    echo -e "${GREEN}Parando os containers do Docker...${NC}"
    cd ..
    docker-compose down
    echo -e "${GREEN}Containers parados.${NC}"
fi

echo -e "${BLUE}Tchau! 👋${NC}"
