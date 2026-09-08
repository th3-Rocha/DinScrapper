# Jobnator

Jobnator is a job scraping and notification system tailored for LinkedIn, featuring a backend server, a mobile app, and a desktop app.

## Project Structure

The repository is divided into 3 main directories, each serving a specific role:

- **`backend/`**: ASP.NET Core backend. Responsible for scraping LinkedIn, storing jobs, and exposing the API.
- **`mobile/`**: React Native (Expo) mobile application. Allows you to view jobs on the go.
- **`desktop/`**: Electron + React desktop application. Runs in your system tray, polls the backend automatically, and triggers native OS notifications for new local jobs.

---

## 🛠️ Prerequisites

To run this project locally, you will need:
- **Node.js** (for the mobile and desktop apps)
- **.NET 8 SDK** (for the backend)
- **PostgreSQL**: The backend requires a PostgreSQL database to store and track scraped job listings.
- **Docker & Docker Compose** (optional, but recommended for easy local setup)

---

## 🗄️ Database Setup

You have two main options for setting up the PostgreSQL database:

### Option 1: Neon Database (Cloud Serverless Postgres)
Using Neon is ideal if you want a free, cloud-hosted database for deployment.
1. Create a free account at [neon.tech](https://neon.tech).
2. Create a new project and copy your database connection string. It will look like this: `postgres://user:password@ep-restless-bird-1234.us-east-2.aws.neon.tech/neondb?sslmode=require`
3. You will use this connection string as the `DATABASE_URL` environment variable for your backend.

### Option 2: Docker Compose (Local Database + Backend)
If you want to run everything locally with zero manual database setup, use Docker Compose. We have provided a `docker-compose.yml` that will start both a local Postgres instance and the backend server.
1. From the root of the project, run:
   ```bash
   docker-compose up --build -d
   ```
2. The database will run on port `5432` and the backend will be available at `http://localhost:5056`.

---

## 🚀 Backend Setup (Manual Run)

If you chose the Neon database or a manual local Postgres, you can run the backend directly:

1. Navigate to the backend folder:
   ```bash
   cd backend
   ```
2. Set your connection string. You can either set the `DATABASE_URL` environment variable, or update `appsettings.json` under `"ConnectionStrings": { "DefaultConnection": "..." }`.
3. Apply database migrations:
   ```bash
   dotnet ef database update
   ```
4. Run the API:
   ```bash
   dotnet run
   ```

---

## 📱 Mobile App (Frontend) Setup

### Local Development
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
4. Scan the QR code with the **Expo Go** app on your phone (must be on the same Wi-Fi network).

### Deployment & Downloading the APK

⚠️ **Important Note about the QR Code:**
When you deploy the backend to a production server, the local Expo QR code (from `expo start`) **will not work for external users**. The QR code only provides a local bundle URL (e.g., `exp://192.168.x.x:8081`). For deployment, you need to configure the mobile app to point to your deployed backend URL, and then generate a standalone APK.

You can build the APK using EAS Build (`eas build -p android --profile preview`). 

📥 **Download the App:**
[INSERT APK DOWNLOAD LINK HERE]

---

## 💻 Desktop Setup & Build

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
You can build standalone executables for your operating system using `electron-builder`:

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
