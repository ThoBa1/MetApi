# MetApi backend

This repository contains the backend code for the MetApi project, which provides meteorological data through a 
RESTful API. The project is built using **ASP.NET Core** on **.NET8** (current LTS version).

## Features
Retrieves weather data from the Swedish Meteorological and Hydrological Institute (SMHI) Open Data API for 2 
parameters (Gust wind and Air temperature) and publishes results with Date and Station name in 
a __strongly-typed__ dataset:

- Fetch current (latest-hour) weather data for all stations
  (https://opendata-download-metobs.smhi.se/api/version/latest/parameter/21/station-set/all/period/latest-hour/data.json)
- Retrieve historical (latest-day or latest-hour) weather data for specific stations
  (https://opendata-download-metobs.smhi.se/api/version/latest/parameter/21/station/188790/period/latest-day/data.json)

## Testing

1. Use the **MetApi.http** file for one-shot testing of the API endpoints
2. Use **Postman** or similar tools for more advanced testing and automation via Swagger UI
3. Execute unit tests and integration tests via the associated MetApiTests **xUnit** project

## Work in Progress

1. **Api Key**, for simplicity, stored in appsettings.json -> in dev env use environment file and SecretManager to avoid 
   check-in of secrets to repo -> in prod env store encrypted in local dbo or Azure Key Vault and implement key rotation; 
   or consider JWT with separated auth server
2. Add **claims** to ClaimsIdentity for role-based authentication and more fine-grained access control if required by specs
3. Add **authorization policies** for different user roles (e.g., admin, user) if required by specs
4. **DelegatingHandler**: SMHI does not ask for a key, but a real-life external api would -> implement a delegating 
   handler to add such a key to outgoing requests
5. Add **caching** for improved performance and reduced load on SMHI API
6. Write XML summaries for all public methods, and write **tech docs**
7. Consider **containerisation** of project if required by specs 
8. Consider **native AOT** if containerized (obs if specs require JWT then not fully supported)
9. Consider **Net.Aspire orchestration** if required by specs
