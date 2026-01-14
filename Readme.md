# 📅 Classroom Reservation System

> An advanced web-based platform for managing university classroom schedules, built with **ASP.NET Core Razor Pages**. It features intelligent conflict detection, role-based security, and academic term management.

![Calendar Screenshot](screenshots/calendar.png)
## 📖 Overview
This project streamlines the process of booking classrooms for instructors and administrators. It replaces manual scheduling with a digital system that automatically detects time conflicts, manages recurring reservations, and maintains a detailed audit log of all activities. Also has two style options.

The system is designed with **security** and **data integrity** in mind, utilizing **ASP.NET Identity** for authentication and a "Soft Delete" mechanism to preserve historical data.

## 🚀 Key Features

### 🔐 For Administrators
* **Academic Term Management:** Define, edit, and terminate academic years. Automatically invalidates reservations outside active terms.
* **Conflict Resolution:** Visual interface to handle conflicting reservation requests (e.g., holidays or overlapping slots).
* **User & Account Management:** Full control over Instructor accounts with secure password assignment.
* **Audit Logging:** Tracks every action (login, reservation changes, approvals) with timestamps and success status.
* **Classroom Management:** View weekly schedules and specific feedback for each classroom.
* **Dark & Light Mode:** Supports multiple themes for better user experience.

### 👨‍🏫 For Instructors
* **Interactive Calendar:** Integrated with **Google Calendar API** for visual scheduling.
* **Smart Booking:** Supports both **one-time** and **recurrent** reservations.
* **Conflict Alerts:** Immediate feedback if a requested slot overlaps with an existing booking or holiday.
* **My Reservations:** Dashboard to view, modify, or cancel (soft delete) approved reservations.

## 🛠️ Tech Stack & Architecture

* **Framework:** ASP.NET Core 7.0 / 8.0 (Razor Pages)
* **Language:** C#
* **Database:** MS SQL Server
* **ORM:** Entity Framework Core (Code-First)
* **Authentication:** ASP.NET Core Identity (Role-Based Authorization)
* **Integrations:** Google Calendar API
* **Architecture Pattern:** N-Tier / Layered Architecture
* **Frontend:** Bootstrap 5, JavaScript, HTML5

## 📷 Application Previews

| Classroom Details | Conflict Warning Modal |
| :---: | :---: |
| ![Calendar](screenshots/classroom.png) | ![Conflict and Some Other Modals](screenshots/modals.png) |

| Admin Panel | Incoming Requests |
| :---: | :---: |
| ![Admin Panel](screenshots/admin-panel.png) | ![Requests](screenshots/requests.png) |

## 💡 Notable Logic

* **Soft Delete:** No data is permanently removed from the database. Delete operations mark records as `Inactive`, ensuring data integrity for reporting.
* **Conflict Logic:** The system checks three types of conflicts:
    1.  Official Holidays
    2.  Existing Approved Reservations
    3.  Pending Requests (for Admins to decide)

## 💻 Getting Started

1.  **Clone the repository**
    ```bash
    git clone [https://github.com/erkinata/ClassroomReservationSystem.git](https://github.com/erkinata/ClassroomReservationSystem.git)
    ```
2.  **Configure Database**
    Update the `appsettings.json` file with your SQL Server connection string.
3.  **Run Migrations**
    ```bash
    dotnet ef database update
    ```
4.  **Run the App**
    ```bash
    dotnet run
    ```
## 👤 Default Login Credentials 

When you run the project for the first time, a default admin account is automatically created:

* **Email:** `admin@classapp.com`
* **Password:** `Admin123!`

*(You can change these credentials or create new users from the Admin Panel)*

## 📄 License
This project is developed for educational purposes as part of the CENG382 at Çankaya University.