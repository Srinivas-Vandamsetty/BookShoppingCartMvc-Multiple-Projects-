using BookShoppingCart.Business.Services;
using BookShoppingCart.Models.Models;
using BookShoppingCart.Models.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookShoppingCart.WebAPI.Controllers;

/// <summary>
/// Manages book genres through conventional ASP.NET Core controller actions.
/// </summary>
[ApiController]
[Route("api/genre")]
public sealed class GenresController(
    IGenreService genres) : ControllerBase
{
    private readonly IGenreService _genres = genres;

    // Returns all genres for public browsing and dropdown lists.
    [HttpGet("GetGenres")]
    [AllowAnonymous]
    public async Task<ActionResult<IEnumerable<GenreDTO>>> GetAll(CancellationToken ct)
    {
        var values = await _genres.GetGenres(ct);
        return Ok(values.Select(Map));
    }

    // Returns one genre when it exists.
    [HttpGet("GetGenreById/{id:int}")]
    [AllowAnonymous]
    public async Task<ActionResult<GenreDTO>> GetById(int id, CancellationToken ct)
    {
        var genre = await _genres.GetGenreById(id, ct);

        if (genre is null)
        {
            return NotFound();
        }

        return Ok(Map(genre));
    }

    // Allows only administrators to create a genre.
    [HttpPost("AddGenre")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<GenreDTO>> Create(GenreDTO request, CancellationToken ct)
    {
        var genre = new Genre
        {
            GenreName = request.GenreName
        };

        await _genres.AddGenre(genre, ct);

        return CreatedAtAction(nameof(GetById), new { id = genre.Id }, Map(genre));
    }

    // Allows only administrators to rename a genre.
    [HttpPut("UpdateGenre")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(GenreDTO request, CancellationToken ct)
    {
        var genre = new Genre
        {
            Id = request.Id,
            GenreName = request.GenreName
        };

        await _genres.UpdateGenre(genre, ct);
        return NoContent();
    }

    // Deletes a genre only when no books reference it.
    [HttpDelete("DeleteGenre/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await _genres.DeleteGenre(id, ct);
        return NoContent();
    }

    private static GenreDTO Map(
        Genre genre)
    {
        return new GenreDTO
        {
            Id = genre.Id,
            GenreName = genre.GenreName
        };
    }
}
