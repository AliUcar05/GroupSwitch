namespace GroupSwitch.Api.DTOs;

// Un effectif sans noms, utilisable par les étudiants.
public sealed record GroupCountDto(int GroupId, int StudentCount);
