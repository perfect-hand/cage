export interface MatchPlayerConfigurationDto {
  playerIndex: number;
  teamIndex: number;
  playerId: string;
  playerType: 'AI';
  deckId: string;
}

export interface MatchConfigurationDto {
  organizationId: string;
  titleId: string;
  titleVersionId: string;
  gameModeId: string;
  gameLevelId: string;
  players: MatchPlayerConfigurationDto[];
}

export interface MatchDto {
  id: string;
  configuration: MatchConfigurationDto;
  match: unknown;
}
