\# Partner Card Control API



\## 1. Project Overview



This project implements a secure ASP.NET Core Web API that allows authorised partners to lock and unlock corporate cards.



The API integrates with the provided mock identity provider, tokenisation service and card platform.



\### Key Features



\- OAuth 2.0 client credentials authentication using JWT.

\- JWT validation including signature, issuer, audience and token lifetime.

\- Role-based authorisation using `CardControl.Write`.

\- JWE decryption using RSA-OAEP-256 and AES-256-GCM.

\- PAN tokenisation through the tokenisation service.

\- Corporate ID validation against an allowlist and the actual card record.

\- Lock and unlock operations through the card platform.

\- Initiating user passed to the card platform for audit purposes.

\- Automated unit tests using xUnit.



\## 2. Technology Stack



\- C#

\- .NET 10

\- ASP.NET Core Web API

\- JWT Bearer Authentication

\- RSA and AES-GCM cryptography

\- REST APIs

\- xUnit

\- Visual Studio 2026



\## 3. Project Structure



```text

starter/

│

├── CardControl.Api/

│   ├── CardControl.Api/

│   │   ├── Controllers/

│   │   ├── Models/

│   │   ├── Services/

│   │   ├── Program.cs

│   │   └── appsettings.json

│   │

│   ├── CardControl.Api.Tests/

│   └── CardControl.Api.sln

│

├── mock-identity-provider/

├── tokenisation-stub/

├── card-platform-stub/

├── tools/

├── .dev-keys/

└── README.md

```



\## 4. Prerequisites



\- .NET 10 SDK

\- Visual Studio 2026 or compatible .NET development environment

\- PowerShell



Check the installed SDK:



```powershell

dotnet --list-sdks

```



\## 5. Configuration



The API uses the following local development service URLs:



| Service | URL |

|---|---|

| Identity Provider | http://localhost:5090 |

| Tokenisation Service | http://localhost:5070 |

| Card Platform | http://localhost:5080 |

| Card Control API | http://localhost:5252 |



Allowed corporate IDs:



\- CORP-1001

\- CORP-2002



The private development key is loaded from `.dev-keys/bank-dev-1.private.pem`.



The development key files are provided by the starter kit and should not be committed to the repository.



\## 6. Running the Application



Open four separate PowerShell terminals from the starter directory.



\### Terminal 1 – Identity Provider



```powershell

dotnet run --project mock-identity-provider --urls http://localhost:5090

```



\### Terminal 2 – Tokenisation Service



```powershell

dotnet run --project tokenisation-stub --urls http://localhost:5070

```



\### Terminal 3 – Card Platform



```powershell

dotnet run --project card-platform-stub --urls http://localhost:5080

```



\### Terminal 4 – Card Control API



```powershell

dotnet run --project ".\\CardControl.Api\\CardControl.Api\\CardControl.Api.csproj" --urls http://localhost:5252

```



Swagger UI:



http://localhost:5252/swagger



Keep all four terminals running while testing.



\## 7. Authentication



The API uses OAuth 2.0 client credentials flow.



Development partner credentials:



```text

Client ID: partner-app

Client Secret: dev-only-partner-app-secret

Scope: api://card-control/.default

```



Request an access token:



```powershell

$TOKEN = (Invoke-RestMethod -Method Post `

&#x20; -Uri http://localhost:5090/oauth2/token `

&#x20; -Body @{

&#x20;   grant\_type = 'client\_credentials'

&#x20;   client\_id = 'partner-app'

&#x20;   client\_secret = 'dev-only-partner-app-secret'

&#x20;   scope = 'api://card-control/.default'

&#x20; }).access\_token

```



The API requires the `CardControl.Write` role.



\## 8. Generating an Encrypted PAN



Generate a JWE encrypted PAN using the provided development tool.



Run from the starter directory:



```powershell

$PAN\_JWE = dotnet run tools/jwe-tool.cs -- encrypt --key .dev-keys/bank-dev-1.public.pem 4111111111111111

```



The JWE uses:



\- Key management algorithm: RSA-OAEP-256

\- Content encryption algorithm: A256GCM

\- Key ID: bank-dev-1



The API decrypts the PAN using the corresponding private key. PAN values are not returned in API responses.



\## 9. API Endpoints



\### Lock a Card



```http

POST /api/cards/lock

```



Headers:



```text

Authorization: Bearer {access\_token}

X-Initiating-User: jane.smith@acme.example

Content-Type: application/json

```



Request body:



```json

{

&#x20; "encryptedPan": "{JWE\_ENCRYPTED\_PAN}",

&#x20; "corporateId": "CORP-1001"

}

```



\### Unlock a Card



```http

POST /api/cards/unlock

```



Uses the same headers and request body as the lock endpoint.



\### PowerShell Example – Lock



```powershell

Invoke-RestMethod -Method Post `

&#x20; -Uri http://localhost:5252/api/cards/lock `

&#x20; -Headers @{

&#x20;   Authorization = "Bearer $TOKEN"

&#x20;   "X-Initiating-User" = "jane.smith@acme.example"

&#x20; } `

&#x20; -ContentType "application/json" `

&#x20; -Body (@{

&#x20;   encryptedPan = $PAN\_JWE

&#x20;   corporateId = "CORP-1001"

&#x20; } | ConvertTo-Json)

```



\## 10. Processing Flow



1\. Partner sends a request containing an encrypted PAN and corporate ID.

2\. API validates the JWT and required role.

3\. API validates the initiating user and requested corporate ID.

4\. API decrypts the PAN using the bank's private key.

5\. API sends the PAN to the tokenisation service and receives a card token.

6\. API retrieves the card details from the card platform.

7\. API verifies that the actual card corporate ID matches the requested corporate ID and is permitted.

8\. API sends the lock or unlock request to the card platform.

9\. The initiating user is forwarded for downstream audit purposes.

10\. API returns the operation result.



\## 11. Error Handling



The API handles the following scenarios:



| HTTP Status | Description |

|---|---|

| 400 | Invalid request or encrypted PAN |

| 401 | Missing or invalid authentication token |

| 403 | Insufficient role or corporate access |

| 404 | Card not found |

| 409 | Card already locked or not locked |

| 422 | Card is cancelled |

| 503 | Downstream service unavailable |

| 502 | Other downstream service error |



\## 12. Automated Tests



The solution includes an xUnit test project:



`CardControl.Api.Tests`



Run tests from the solution directory:



```powershell

dotnet test

```



The current automated test suite includes four corporate validation test cases covering:



\- CORP-1001 – Allowed

\- CORP-2002 – Allowed

\- CORP-3003 – Rejected

\- Unknown corporate – Rejected



\*\*Test result:\*\* 4 passed, 0 failed.



Additional end-to-end scenarios manually verified:



\- Successful card lock.

\- Successful card unlock.

\- Corporate ID mismatch rejected with HTTP 403.

\- Read-only partner rejected with HTTP 403.

\- Unauthenticated request rejected with HTTP 401.



\## 13. Assumptions and Shortcuts



\- The supplied mock services are used instead of real banking infrastructure.

\- The allowed corporate IDs are configured in application settings.

\- The development RSA private key is used for local testing only.

\- The tokenisation and card platform services are trusted internal dependencies.

\- The partner client credentials and development URLs are for local testing only.

\- The initiating user is received through the `X-Initiating-User` header as specified in the assessment.

\- The implementation focuses on the assessment requirements rather than production deployment and infrastructure.



\## 14. AI Usage



AI assistance was used during development for:



\- Understanding the assessment requirements.

\- Reviewing the application architecture and implementation approach.

\- Troubleshooting .NET build and runtime issues.

\- Supporting JWT authentication and JWE decryption implementation.

\- Reviewing API integration and error handling.

\- Creating and refining automated tests and documentation.



All generated code was reviewed, implemented, built and tested as part of the development process.



\## 15. Time Spent



Approximately 3 hours.



\## 16. Future Improvements



\- Add integration tests using a test server and mocked downstream services.

\- Add structured logging with sensitive data redaction.

\- Add resilience policies, including retry and timeout handling.

\- Add configuration management and secure key storage for production.

\- Add CI/CD pipeline and automated security scanning.



