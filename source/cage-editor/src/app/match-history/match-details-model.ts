import { MatchHistoryDto } from './match-history-model';

export interface MatchAttributeValueDto {
  type: string;
  value: unknown;
}

export interface MatchEntityDto {
  id: number;
  attributes: Record<string, MatchAttributeValueDto>;
  tags: string[];
}

export interface MatchEventDto {
  $type: string;
  [property: string]: unknown;
}

export interface MatchStateDto {
  entityManager: { entities: MatchEntityDto[] };
  eventManager: { handledEvents: MatchEventDto[] };
}

export interface MatchDetailsDto extends MatchHistoryDto {
  match: MatchStateDto;
}
