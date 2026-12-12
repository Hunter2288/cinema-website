(function (root, createCatalogFilters) {
  const catalogFilters = createCatalogFilters();

  if (typeof module === "object" && module.exports) {
    module.exports = catalogFilters;
  }

  if (root) {
    root.catalogFilters = catalogFilters;
  }
})(typeof window === "undefined" ? globalThis : window, function () {
  const genresOf = movie => String(movie.genre || "").split(",").map(genre => genre.trim()).filter(Boolean);

  const dateKey = value => {
    const date = new Date(value);
    return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
  };

  return {
    getGenres(movies) {
      return [...new Set(movies.flatMap(genresOf))].sort((a, b) => a.localeCompare(b, "uk"));
    },

    filterMovies(movies, sessions, { query = "", genre = "", date = "" } = {}, now = new Date()) {
      const currentTime = new Date(now);
      const normalizedQuery = String(query).trim().toLocaleLowerCase("uk-UA");
      const normalizedGenre = String(genre).trim().toLocaleLowerCase("uk-UA");

      return movies.filter(movie => {
        if (!normalizedQuery && movie.releaseDate && new Date(movie.releaseDate) > currentTime) return false;

        const movieGenres = genresOf(movie);
        const titleMatches = String(movie.title || "").toLocaleLowerCase("uk-UA").includes(normalizedQuery);
        const genreMatches = movieGenres.some(value => value.toLocaleLowerCase("uk-UA").includes(normalizedQuery));
        if (!titleMatches && !genreMatches) return false;
        if (normalizedGenre && !movieGenres.some(value => value.toLocaleLowerCase("uk-UA") === normalizedGenre)) return false;
        if (date && !sessions.some(session =>
          session.movieId === movie.id &&
          new Date(session.startTime) > currentTime &&
          dateKey(session.startTime) === date)) return false;

        return true;
      });
    },

    clearFilters(genreInput, dateInput) {
      genreInput.value = "";
      dateInput.value = "";
    },

    dateKey
  };
});
