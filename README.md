# DOMINARA

### A Country-Based Strategy Game

**Dominara** is a web-based country strategy game developed using C#, ASP.NET Core and MongoDB. It provides an interactive gaming environment centred around countries, game management and strategic decision-making.

The project demonstrates the practical application of software development, database management, API integration and web technologies in building a functional application.

<p align="center">

  **[PLAY DOMINARA](https://dominara-game2026-bgepf9gjf6cqfbak.southafricanorth-01.azurewebsites.net/)**

  *Explore the live application.*

</p>

---

## Technologies Used

| Technology | Purpose |
|---|---|
| C# | Backend development and application logic |
| ASP.NET Core | Web application framework |
| MongoDB Atlas | Database management and data persistence |
| MongoDB.Driver | Database connectivity |
| JSON | Structured country catalogue data |
| Groq API | AI integration |
| HTML, CSS and JavaScript | Web interface development |
| Git and GitHub | Version control and source code management |
| Microsoft Azure | Application hosting and deployment |

## Key Features

- **Country Management:** Structured country information and country-related data management.
- **Database Integration:** MongoDB integration for storing and retrieving application data.
- **Country Catalogue:** JSON-based country catalogue supporting the game's country information.
- **Game Management:** Game-related data and functionality.
- **Game Events:** Database support for managing game events.
- **AI Integration:** Incorporates AI capabilities through the Groq API.
- **Web-Based Access:** Deployed on Microsoft Azure and accessible through a web browser.

## Application Architecture

The application uses a modular structure to organise its functionality and separate different software responsibilities.

```text
Dominara/
│
├── Controllers/
├── Data/
├── Models/
├── Repositories/
├── Services/
├── Views/
├── wwwroot/
├── Properties/
├── Program.cs
└── Dominara.csproj

Country-catalogue/
└── Country data (JSON)
```

## Database

Dominara uses MongoDB Atlas for database management and persistence.

The database includes the following collections:

- Countries
- Game
- GameEvents

The database supports the storage and retrieval of information required by the application's functionality.

## AI Integration

The application integrates the Groq API to explore the use of AI capabilities within a web-based strategy game.

## Deployment

Dominara is deployed using **Microsoft Azure App Service**.

**Live Application:**  
https://dominara-game2026-bgepf9gjf6cqfbak.southafricanorth-01.azurewebsites.net/

## Running Locally

### Prerequisites

- Visual Studio 2026 or a compatible .NET development environment.
- Compatible .NET SDK.
- MongoDB Atlas account or configured MongoDB instance.
- Groq API key for AI-dependent functionality.

### Installation

Clone the repository:

```bash
git clone https://github.com/CodebyAmo/Dominara.git
```

Open `Dominara.slnx` in Visual Studio and restore the required NuGet packages.

Configure the MongoDB connection string and Groq API key using secure local configuration or environment variables.

Ensure the country catalogue JSON file is available at the path expected by the application.

Build and run the application.

## Development Focus

Dominara demonstrates practical experience in:

- Object-oriented programming with C#.
- ASP.NET Core web application development.
- Database integration and management using MongoDB.
- Working with structured JSON data.
- Software architecture and separation of responsibilities.
- External API integration.
- Version control and collaborative development practices.
- Cloud application deployment using Microsoft Azure.

## Project Status

**Deployed and functional.**

Dominara is an independently developed software project, with opportunities for continued enhancement and expansion.

## Developer

**CodebyAmo**


[GitHub Profile](https://github.com/CodebyAmo)

---

*Developed with C#, ASP.NET Core, MongoDB and Microsoft Azure.*

[GitHub Profile](https://github.com/CodebyAmo)

---

*Built with C#, ASP.NET Core and MongoDB.*
