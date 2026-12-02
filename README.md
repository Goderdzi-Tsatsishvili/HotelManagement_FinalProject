# HotelManagement — სასტუმროს მართვის სისტემა

**HotelManagement** არის სრულფასოვანი (Full-Stack) ვებ-აპლიკაცია სასტუმროს ოპერაციების, ოთახების, ჯავშნებისა და მომხმარებლების მართვისთვის. პროექტი აგებულია თანამედროვე არქიტექტურული პრინციპების დაცვით, კონტეინერიზებულია Docker-ის საშუალებით და აღჭურვილია ავტომატიზებული CI/CD სისტემით.

---

## ძირითადი შესაძლებლობები

* **ავთენტიფიკაცია და ავტორიზაცია:** მომხმარებელთა რეგისტრაცია, ავტორიზაცია და როლებზე დაფუძნებული წვდომის კონტროლი (ASP.NET Identity).
* **ოთახების მართვა:** ნომრების კატეგორიების, სტატუსების, ფასებისა და ხელმისაწვდომობის კონტროლი.
* **ჯავშნების სისტემა:** ჯავშნების შექმნა, განახლება, გაუქმება და დატვირთულობის მონიტორინგი.
* **თანამედროვე ინტერფეისი:** სწრაფი და რეაქტიული SPA (Single-Page Application) ინტერფეისი.
* **კონტეინერიზაცია და ჯანმრთელობის შემოწმება (Healthchecks):** ყველა სერვისის იზოლირებული გაშვება და ავტომატური მონიტორინგი Docker Compose-ის მეშვეობით.

---

## ტექნოლოგიური სტეკი

### Backend
* **პლატფორმა:** C# / .NET 10
* **არქიტექტურა:** Clean Architecture (Domain, Application, Infrastructure, API ფენები)
* **მონაცემთა ბაზა:** Entity Framework Core (Code-First მიდგომა)
* **უსაფრთხოება:** ASP.NET Core Identity & Role-Based Authorization
* **ტესტირება:** xUnit, Moq, FluentAssertions

### Frontend
* **ფრეიმვორკი:** Angular & TypeScript
* **სტეიტის მართვა:** Angular Signals
* **სტილიზაცია:** SCSS
* **ვებ-სერვერი:** Nginx (SPA მარშრუტიზაციის მხარდაჭერით)

### DevOps & ინფრასტრუქტურა
* **კონტეინერიზაცია:** Docker & Docker Compose
* **CI/CD:** GitHub Actions (ავტომატური ტესტირება და დეპლოიმენტი `main` ბრენჩზე)
* **სერვერი:** Ubuntu Linux VM

---

## პროექტის სტრუქტურა

```text
HotelManagement/
├── HotelManagement-API/          # .NET 10 Backend (Clean Architecture)
│   ├── Domain/                   # ბიზნეს ენთითები და ძირითადი წესები
│   ├── Application/              # ბიზნეს ლოგიკა, სერვისები, DTO-ები
│   ├── Infrastructure/           # მონაცემთა ბაზა, Identity, გარე სერვისები
│   ├── API/                      # კონტროლერები, Middleware, Dockerfile
│   └── Tests/                    # Unit და Integration ტესტები (xUnit)
├── HotelManagement-Client/       # Angular Frontend
│   └── HMS-Client/               # Angular აპლიკაცია, Nginx კონფიგურაცია, Dockerfile
├── .github/
│   └── workflows/
│       └── deploy.yml            # GitHub Actions CI/CD პაიპლაინი
└── docker-compose.yml            # სერვისების ორკესტრაცია
```
გაშვების ინსტრუქცია (Docker)
წინაპირობები
Docker და Docker Compose

Git

ნაბიჯები
დააკლონირეთ რეპოზიტორია:

Bash
git clone [https://github.com/](https://github.com/)<თქვენი-მომხმარებელი>/HotelManagement.git
cd HotelManagement
გარემოს ცვლადების (Environment Variables) კონფიგურაცია:
შექმენით .env ფაილი პროექტის მთავარ დირექტორიაში და მიუთითეთ საჭირო კონფიგურაცია (მონაცემთა ბაზის კავშირის სტრიქონი, JWT გასაღებები და სხვ.).

ააწყვეთ და გაუშვით კონტეინერები:

Bash
docker compose up -d --build
შეამოწმეთ სერვისების სტატუსი:

Bash
docker compose ps
ყველა კონტეინერს (HMS-Client, hotelmanagement-api, მონაცემთა ბაზა) უნდა ჰქონდეს სტატუსი Up (healthy).

წვდომის მისამართები
Frontend (ვებ-აპლიკაცია): http://localhost:4200

Backend API / Swagger: http://localhost:<API_PORT>/swagger

ტესტების გაშვება
Backend-ის ტესტების გასაშვებად შეასრულეთ შემდეგი ბრძანება API-ს დირექტორიიდან:

Bash
dotnet test --configuration Release
CI/CD და დეპლოიმენტი (GitHub Actions)
main ბრენჩზე ნებისმიერი ცვლილების ატვირთვისას (git push origin main), ავტომატურად ეშვება .github/workflows/deploy.yml პაიპლაინი, რომელიც ასრულებს შემდეგ ეტაპებს:

კოდის შემოწმება და ბილდი;

ავტომატური ტესტების გაშვება;

SSH-ით დაკავშირება Ubuntu სერვერთან;

ახალი კოდის ჩამოტვირთვა და Docker კონტეინერების განახლება.

საჭირო GitHub Secrets
პროექტის პარამეტრებში (Settings → Secrets and variables → Actions) გაწერილი უნდა იყოს:

VM_HOST — სერვერის IP მისამართი

VM_USER — სერვერის მომხმარებლის სახელი

VM_SSH_KEY — სერვერთან დასაკავშირებელი პირადი SSH გასაღები
