# Backend (.NET 8)
Commands:
- dotnet restore
- dotnet run

Swagger: http://localhost:5084/swagger (port varies; check console).

Environment:
- JWT key configured in appsettings.json (change in production).

Endpoints:
- POST /api/v1/auth/register { email, password }
- POST /api/v1/auth/login { email, password } -> { token }
- GET  /api/v1/projects (auth)
- POST /api/v1/projects { title, description } (auth)
- DELETE /api/v1/projects/{id} (auth)
- GET  /api/v1/projects/{projectId}/tasks (auth)
- POST /api/v1/projects/{projectId}/tasks { title, dueDate } (auth)
- PUT  /api/v1/projects/{projectId}/tasks/{taskId} { title?, dueDate?, isCompleted? } (auth)
- DELETE /api/v1/projects/{projectId}/tasks/{taskId} (auth)
- POST /api/v1/projects/{projectId}/tasks/{taskId}/toggle (auth)
- POST /api/v1/projects/{projectId}/schedule { tasksPerDay, startDate } (auth)