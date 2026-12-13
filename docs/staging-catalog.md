# Staging film catalog and manager account

The staging API seeds 20 real films with Ukrainian plot summaries and local poster files in `frontend/images/movies/`. When its existing database contains demo movies, the seeder updates the first 20 records in place, keeps their sessions and ticket references, and marks extra demo movies as drafts.

Poster artwork was downloaded from [The Movie Database](https://www.themoviedb.org/); plot summaries are original Ukrainian summaries for this catalog. The site footer displays TMDB's approved logo and required notice. TMDB's developer API and content are free for non-commercial use with attribution; commercial use requires a separate license. See [TMDB's attribution rules](https://developer.themoviedb.org/docs/faq).

To create or update the staging manager account, set these Render environment variables before deploying:

| Variable | Value |
| --- | --- |
| `ManagerAccount__Email` | Manager's email address |
| `ManagerAccount__Password` | Initial password |
| `ManagerAccount__FirstName` | Optional display first name |
| `ManagerAccount__LastName` | Optional display last name |

The seeder stores only an ASP.NET Identity password hash. It does not put the password in source control. On startup, the configured email is assigned the Manager role and the configured password is hashed using the app's standard password hasher.
