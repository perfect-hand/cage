export interface DeckListCardDto {
  cardId: string;
  count: number;
}

export interface DeckListDto {
  id: string;
  name: string;
  cards: DeckListCardDto[];
  isValid: boolean;
}

export interface DeckListRequestDto {
  name: string;
  cards: DeckListCardDto[];
}

export interface DeckListCardOptionDto {
  id: string;
  name: string;
  cardSetName: string;
  cardTypeId: string;
  cardTypeName: string;
}
