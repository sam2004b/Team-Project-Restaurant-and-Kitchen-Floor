# Restaurant Floor & Kitchen Management System

A full-stack restaurant management application built with **ASP.NET Core 8, React, TypeScript, and PostgreSQL**.

The system provides an electronic customer menu and a role-based restaurant management workspace for administrators, reception managers, waiters, and chefs. It supports restaurant configuration, staff management, table assignments, order processing, kitchen workflows, billing, and order history.

The complete application is containerized using Docker Compose, allowing developers to run the frontend, backend, and database together.

## Table of Contents

1. [Technologies](#technologies)
2. [Requirements](#requirements)
3. [Getting Started with Docker](#getting-started-with-docker)
4. [Application URLs](#application-urls)
5. [Demo Login Credentials](#demo-login-credentials)
6. [User Roles](#user-roles)
7. [Available Features](#available-features)
8. [Order and Kitchen Workflow](#order-and-kitchen-workflow)
9. [Useful Docker Commands](#useful-docker-commands)
10. [Project Structure](#project-structure)
11. [Important Notes](#important-notes)

## Technologies

| Component | Technology |
|---|---|
| Frontend | React, TypeScript, Vite |
| Backend | ASP.NET Core 8 Web API |
| Database | PostgreSQL 16 |
| ORM | Entity Framework Core |
| Authentication | ASP.NET Core Identity |
| Real-time communication | SignalR |
| Frontend web server | Nginx |
| Containerization | Docker & Docker Compose |
| API documentation | Swagger / OpenAPI |

## Requirements

To run the application locally, you only need:

- **Docker Desktop** with Docker Compose
- An internet connection for the initial Docker image and dependency downloads
- A copy of this repository

**You do not need to install Node.js, npm, .NET SDK, PostgreSQL, or Nginx separately.** These tools run inside Docker containers.

## Getting Started with Docker

### 1. Get the project

Clone the repository:

```bash
git clone https://github.com/sam2004b/Team-Project-Restaurant-and-Kitchen-Floor.git
cd Team-Project-Restaurant-and-Kitchen-Floor
```

Alternatively, download the project ZIP from GitHub and extract it.

### 2. Configure environment variables

Create a `.env` file from the provided `.env.example`.

On Windows PowerShell:

```powershell
Copy-Item .env.example .env
```

On macOS or Linux:

```bash
cp .env.example .env
```

Open `.env` and configure the database and development seed settings:

```env
DB_NAME=restaurant_db
DB_USER=restaurant_app
DB_PASSWORD=your_private_database_password
SEED_PASSWORD=your_private_development_password
MENU_RESTAURANT_ID=1
INVITATION_DEV_TOKEN_RESPONSE=true
```

- `DB_NAME`: PostgreSQL database name.
- `DB_USER`: PostgreSQL database username.
- `DB_PASSWORD`: PostgreSQL database password.
- `SEED_PASSWORD`: Password used for all seeded development accounts.
- `MENU_RESTAURANT_ID`: Restaurant ID used by the customer menu.
- `INVITATION_DEV_TOKEN_RESPONSE`: Enables development invitation-token responses for local testing.

Choose a strong password for `SEED_PASSWORD`. It must satisfy ASP.NET Core Identity's configured password requirements.

**Never commit `.env` or real passwords to GitHub.**

### 3. Build and start the application

Make sure Docker Desktop is running.

From the project root, execute:

```bash
docker compose up --build -d
```

This command builds and starts three services:

- **db:** PostgreSQL database.
- **api:** ASP.NET Core backend.
- **frontend:** React application served through Nginx.

Docker Compose creates the internal network automatically.

The API is configured to apply database migrations on startup.

### 4. Initialize sample data

For a new development database, run:

```bash
docker compose run --rm api --seed
```

This populates the database with development sample data, including:

- Test user accounts and roles.
- Restaurant records.
- Staff memberships.
- Restaurant tables and assignments.
- Example dishes and ingredients.
- Development invitation data.

The seeder is designed to avoid duplicating existing sample records.

### 5. Open the application

Once all containers are running, open:

**Customer Menu:** http://localhost:5173

**Staff Login:** http://localhost:5173/login

The application is now ready for local development and testing.

## Application URLs

| Service | URL |
|---|---|
| Customer Menu | http://localhost:5173 |
| Login Page | http://localhost:5173/login |
| Backend API | http://localhost:5020 |
| API Documentation (Swagger) | http://localhost:5020/swagger |
| API through Nginx | http://localhost:5173/api/dishes |
| Database Health Check | http://localhost:5020/health/db |

Frontend requests under `/api/` are forwarded by Nginx to the backend container.

For example:

```text
http://localhost:5173/api/dishes
```

is forwarded internally to:

```text
http://api:8080/dishes
```

This allows the frontend and backend to communicate through Docker without hard-coded machine-specific IP addresses.

## Demo Login Credentials

The database seeder creates development accounts for each main staff role.

All seeded accounts use the same password configured in your `.env` file:

```env
SEED_PASSWORD=your_private_development_password
```

### Main role accounts

| Role | Username | Email |
|---|---|---|
| Administrator | `admin` | admin@restaurant.test |
| Waiter | `waiter` | waiter@restaurant.test |
| Chef | `chef` | chef@restaurant.test |
| Reception Manager | `reception` | reception@restaurant.test |

### Additional test accounts

The seeder also creates additional staff accounts:

| Role | Username | Email |
|---|---|---|
| Waiter | `ivan` | ivan@restaurant.test |
| Waiter | `maria` | maria@restaurant.test |
| Chef | `anna` | anna@restaurant.test |

### Password for all accounts

Use the password you configured under `SEED_PASSWORD` in your `.env` file.

For example, if your local `.env` contains:

```env
SEED_PASSWORD=MyPrivateDevPassword123!
```

then that is the password for all the seeded accounts.

The example above is illustrative. Use your own private password.

### How to log in

1. Start the application using Docker Compose.
2. Run the database seeder:

   ```bash
   docker compose run --rm api --seed
   ```

3. Open http://localhost:5173/login.
4. Enter one of the usernames listed above.
5. Enter your configured `SEED_PASSWORD`.
6. Log in to access the account's available workspace.

**Important notes:**

- The accounts are intended for local development and testing.
- Additional accounts may have different restaurant memberships and table assignments.
- The `admin`, `waiter`, `chef`, and `reception` accounts are associated with the seeded development restaurants.
- The `reception` account has a separate active membership and a revoked membership in the seeded restaurant data.
- These are development credentials, not production accounts.
- Never publish your actual `.env` password in this README or commit it to GitHub.

## User Roles

The application provides separate workspaces and permissions for different restaurant staff roles.

### 1. Administrator

- Manage restaurant staff and invitations.
- Configure restaurant settings.
- Manage dishes and ingredients.
- View restaurant order history.
- Search and filter historical orders.
- Review order details and associated activity.

### 2. Reception Manager

- Access staff management functionality.
- Manage restaurant settings.
- Manage dishes and their availability.

### 3. Waiter

- View assigned restaurant tables.
- Manage table orders.
- Add dishes and quantities to orders.
- Submit orders to the kitchen.
- Add or amend eligible orders.
- Cancel eligible orders.
- Receive kitchen and order notifications.
- Track dish preparation and serving status.
- Generate bills and record payments.
- Access permitted order history.

### 4. Chef

- View incoming kitchen orders.
- View orders grouped by table and kitchen submission.
- Track individual dish preparation statuses.
- Update dish preparation progress.
- Manage dish availability.

## Available Features

### 1. Customer Menu

- View available dishes.
- Browse dishes by category.
- View dish prices and descriptions.
- View ingredients.
- View dish photographs.
- Refresh the menu to retrieve updated information.
- Handle loading and API errors.

### 2. Dish Management

- Create new dishes.
- Edit existing dish information.
- Manage ingredients.
- Change dish availability.
- Upload and replace dish photographs.
- Retrieve dish details and manage the dish list.
- Allow chefs to manage dish availability through their workspace.

### 3. Staff Management and Authentication

- Staff login and session management.
- Role-based access for restaurant staff.
- Create and manage staff memberships.
- Invite staff members to join a restaurant.
- Accept invitations through invitation tokens.
- Manage staff access and membership status.
- Keep staff operations scoped to their assigned restaurant.

### 4. Restaurant and Table Management

- Configure restaurant settings.
- Manage restaurant dining tables.
- Associate waiters with tables.
- Provide waiters with access to their assigned tables.
- Maintain restaurant-specific table and order data.

### 5. Waiter Order Management

- View assigned tables and their active orders.
- Create orders for restaurant tables.
- Add dishes and quantities to an order.
- Add notes to order items.
- Submit orders to the kitchen.
- Submit additional items to an existing order.
- Amend eligible order items.
- Cancel eligible orders with confirmation.
- Track order status and kitchen progress.
- Receive notifications about order updates.

### 6. Kitchen Management

- View incoming orders in the kitchen workspace.
- Separate kitchen orders by table.
- Group dishes by kitchen submission.
- View dish names, quantities, and order notes.
- Track preparation status for individual dishes.
- Update dish statuses as preparation progresses.
- Mark dishes as ready or served through the kitchen workflow.
- Receive kitchen updates through SignalR.

### 7. Billing and Payments

- Generate bills for eligible restaurant orders.
- Calculate order totals.
- Record payment information.
- Maintain payment records associated with orders.
- Preserve billing and payment status.
- Support the waiter billing workflow based on dish serving progress.

### 8. Order Cancellation and Audit History

- Cancel eligible orders.
- Prevent cancellation of orders that have already been paid.
- Maintain a distinct `Cancelled` order status.
- Record order changes in audit records.
- Preserve before-change snapshots for historical review.
- Track cancellation activity without treating cancelled orders as paid orders.

### 9. Order History

- Search historical orders.
- Filter orders by table number.
- Filter orders by status.
- Filter by date range.
- Search using supported order search criteria.
- Filter by waiter where authorized.
- View individual order details.
- Review order history events and recorded changes.

### 10. Backend and Database

- REST API for restaurant operations.
- PostgreSQL integration using Entity Framework Core.
- Database migrations.
- Development seed data.
- Restaurant-scoped data access.
- Role-based authorization.
- Order persistence and audit records.
- Billing and payment persistence.
- Swagger API documentation.
- Persistent PostgreSQL and uploaded-image Docker volumes.

## Order and Kitchen Workflow

The application supports a workflow connecting waiters, chefs, and restaurant administrators.

1. **Table assignment:** A waiter accesses the tables assigned to them.
2. **Order creation:** The waiter creates an order and adds dishes, quantities, and notes.
3. **Kitchen submission:** The waiter submits the order to the kitchen.
4. **Kitchen preparation:** The chef receives the order and updates the preparation status of individual dishes.
5. **Serving:** The kitchen updates dishes as they become ready and are served.
6. **Billing:** The waiter handles billing when the order is eligible for payment according to the serving workflow.
7. **Payment:** Payment information is recorded and the order's payment status is maintained.
8. **Order history:** Order events and changes are available for authorized historical review.

Additional order submissions and eligible amendments or cancellations are supported by the order workflow.

## Useful Docker Commands

All commands should be run from the project root.

**Start the application:**

```bash
docker compose up -d
```

**Rebuild and start after code changes:**

```bash
docker compose up --build -d
```

**View running services:**

```bash
docker compose ps
```

**View backend logs:**

```bash
docker compose logs --tail=100 api
```

**View frontend logs:**

```bash
docker compose logs --tail=100 frontend
```

**View database logs:**

```bash
docker compose logs --tail=100 db
```

**Follow backend logs continuously:**

```bash
docker compose logs -f api
```

**Stop the application:**

```bash
docker compose down
```

**Restart the application:**

```bash
docker compose up -d
```

Docker volumes preserve database data and uploaded images when containers are normally stopped or recreated.

**Warning:** Avoid `docker compose down -v` unless you intentionally want to delete stored Docker volume data.

## Project Structure

```text
Team-Project-Restaurant-and-Kitchen-Floor/
├── compose.yaml
├── .env.example
├── README.md
│
├── backend/
│   ├── README.md
│   ├── RestaurantManagement.sln
│   ├── Restaurant.Api/
│   │   ├── Dockerfile
│   │   ├── Controllers/
│   │   ├── Data/
│   │   ├── Dtos/
│   │   ├── Hubs/
│   │   ├── Migrations/
│   │   ├── Models/
│   │   ├── Security/
│   │   ├── Seeding/
│   │   ├── Services/
│   │   └── wwwroot/
│   │
│   └── Restaurant.Api.Tests/
│
└── FrontEnd/
    └── React/
        ├── Dockerfile
        ├── nginx.conf
        ├── package.json
        ├── src/
        └── README.md
```

For detailed backend API documentation, see [Backend README](backend/README.md).

For frontend development instructions, see [Frontend README](FrontEnd/React/README.md).

## Important Notes

- This Docker configuration is intended for **local development and testing**, not public production deployment.
- Each developer should create their own private `.env` file.
- Never commit database passwords, seed passwords, or other secrets to GitHub.
- The initial Docker build requires an internet connection.
- Database migrations are configured to run when the API starts.
- The application uses restaurant-scoped staff sessions and role-based authorization.
- Development seed accounts and invitation token exposure are intended only for isolated local development.
- The frontend is served through Nginx on port `5173`.
- The backend API is exposed on port `5020`.
- PostgreSQL is exposed locally on port `5435` and runs on port `5432` inside Docker.
- After changing the React source code, rebuild the frontend container to include the updated production build.
- Avoid deleting Docker volumes unless you intentionally want to remove persisted database or uploaded-image data.