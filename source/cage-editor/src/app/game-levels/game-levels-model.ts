export interface GameLevelDto {
  id: string;
  name: string;
  playerCount: number;
}

export interface GameLevelRequestDto {
  name: string;
  playerCount: number;
}
