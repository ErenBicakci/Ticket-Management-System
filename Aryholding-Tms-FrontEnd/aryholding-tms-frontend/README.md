# Frontend

Vue 3 single-page app for the [Ticket Management System](../../README.md): sign-in, ticket board, department
and role management, and user statistics. State is kept in Pinia and charts are drawn with Chart.js.

```bash
npm ci
npm run serve   # http://localhost:8080
npm run lint
npm run build
```

The dev server proxies `/api` to the APISIX gateway on `http://localhost:9080` (see `vue.config.js`), so the
backend has to be running.
