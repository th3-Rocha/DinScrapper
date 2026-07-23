# DinScrapper

DinScrapper is a job scraping and notification system tailored for LinkedIn, featuring a backend server, a mobile app, and a desktop app.

## Project Structure

The repository is divided into 3 main directories, each serving a specific role:

- **`backend/`**: ASP.NET Core backend. Responsible for scraping LinkedIn, storing jobs, and exposing the API.
- **`mobile/`**: React Native (Expo) mobile application. Allows you to view jobs on the go.
- **`desktop/`**: Electron + React desktop application. Runs in your system tray, polls the backend automatically, and triggers native OS notifications for new local jobs.

---

## Prerequisites

To run this project, you will need:
- **Node.js** (for the mobile and desktop apps)
- **.NET 8 SDK** (for the backend)
- **PostgreSQL**: The backend requires a PostgreSQL database to store and track scraped job listings.

---

## Backend Setup

1. Navigate to the backend folder:
   ```bash
   cd backend
   ```
2. Update the connection string:
   Open `appsettings.json` (or use environment variables) and set your PostgreSQL connection string under `"ConnectionStrings": { "DefaultConnection": "..." }`.
3. Apply database migrations:
   ```bash
   dotnet ef database update
   ```
4. Run the API:
   ```bash
   dotnet run
   ```

---

## Desktop Setup & Build

1. Navigate to the desktop folder:
   ```bash
   cd desktop
   ```
2. Install dependencies:
   ```bash
   npm install
   ```
3. Run in development mode:
   ```bash
   npm run dev
   ```

### Building the Desktop App
You can build standalone executables for your operating system so you don't need to run it via Node.js every time. We use `electron-builder`:

- **Linux (AppImage)**: 
  ```bash
  npm run build:linux
  ```
- **Windows (.exe)**: 
  ```bash
  npm run build:win
  ```
- **macOS (.dmg)**: 
  ```bash
  npm run build:mac
  ```

The compiled installers and binaries will be generated inside the `desktop/dist/` directory.

---

## Mobile Setup

1. Navigate to the mobile folder:
   ```bash
   cd mobile
   ```
2. Install dependencies:
   ```bash
   npm install
   ```
3. Start Expo:
   ```bash
   npx expo start
   ```
