# DOMINARA

### A Country-Based Strategy Game

Dominara is a web-based strategy game developed using C#, ASP.NET Core and MongoDB. The project explores the development of an interactive strategy environment where players engage with countries, game data and strategic decision-making.

The application combines backend development, database management, structured data and AI integration to deliver a technology-driven gaming experience.

## Technologies

- **C#** – Application logic and backend development.
- **ASP.NET Core** – Web application framework.
- **MongoDB Atlas** – Database management and data persistence.
- **MongoDB.Driver** – Database connectivity.
- **JSON** – Structured country catalogue data.
- **Groq API** – AI integration.
- **HTML, CSS and JavaScript** – Web interface development.
- **Git and GitHub** – Version control.

## Features

- Country-based game environment.
- Structured country information through a JSON catalogue.
- MongoDB integration for managing game data.
- Game and event data management.
- AI integration through the Groq API.

## Architecture

The project uses a modular application structure that separates controllers, models, repositories and services.

```text
Dominara/
├── Controllers/
├── Data/
├── Models/
├── Repositories/
├── Services/
├── Views/
├── wwwroot/
├── Program.cs
└── Dominara.csproj

Country-catalogue/
└── Country data (JSON)
```

## Database

MongoDB Atlas is used to manage the application's data. The database includes collections for:

- Countries
- Game
- GameEvents

## Getting Started

**Requirements**
- .NET SDK compatible with the project.
- MongoDB Atlas configuration.
- Groq API credentials for AI functionality.

**Installation**

```bash
git clone https://github.com/CodebyAmo/Dominara.git
```

Open `Dominara.slnx` in Visual Studio, restore dependencies, configure the required environment variables and run the application.

## Project Status

Dominara is an ongoing development project, with opportunities for further enhancements to gameplay, functionality and user experience.

## Developer

**CodebyAmo**



[GitHub Profile](https://github.com/CodebyAmo)

---

*Built with C#, ASP.NET Core and MongoDB.*
