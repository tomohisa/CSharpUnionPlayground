# Cards · C# 15 の closed record で作るトランプゲーム

.NET 11 SDK で起動し、ブラウザで [localhost:5084](http://localhost:5084/) を開きます。

```sh
dotnet run --project samples/cards
```

- [ババ抜き](http://localhost:5084/) は CPU 3人と対戦します。裏向きの札を引き、同じランクのペアが揃うと捨て札の山へ送ります。CPU は「CPU の手番を見る」で1手ずつ進みます。選んだ札が相手の手札から移動し、捨てるペアは表向きの2枚として表示されます。最後にジョーカーを持つ席が負けです。
- [大富豪](http://localhost:5084/daifugo.html) も4人制です。プレイヤーは手札から1枚以上を選びます。場に合う組だけ出せるほか、パスや「出せる組を選ぶ」も使えます。CPU は同じく1手ずつ進めます。

## 配列を作る代わりに、札セットから始める

北尾英之さんの『[トランプを C# 15 の closed クラスで書いてみた](https://speakerdeck.com/panda728/closed-to-null-dot-union2)』では、カードのケースを網羅しても、確保しただけの配列の要素には `null` が残る問題を扱っています。このサンプルでは、札を使う側が有効なセットを選び、山から引いた結果を受け取ります。

```csharp
var pile = CardSet.Full.Shuffle(Random.Shared);

switch (pile.Draw(2))
{
    case DrawManyResult.Drawn(var twoCards, var remaining):
        Console.WriteLine($"{twoCards.Count} 枚引いた。山には {remaining.Count} 枚。");
        break;
    case DrawManyResult.InsufficientCards(var available):
        Console.WriteLine($"山には {available} 枚しかない。");
        break;
}
```

| ドメインの操作 | 意味 |
|---|---|
| `CardSet.Standard` | ジョーカーなしの52枚を用意 |
| `CardSet.OldMaid` | ジョーカー1枚を含む53枚を用意 |
| `CardSet.Full` | 区別できるジョーカー2枚を含む54枚を用意 |
| `Shuffle(random)` | 札セットからシャッフル済みの山を作る |
| `Draw()` / `Draw(2)` | 札と残りの山を返す。引けない場合は空または枚数不足を返す |
| `Deal(4).ForSeat(0)` | 時計回りに配った、0番席の手札を得る |

## ドメインモデルの設計

### スートとランクは選択型、通常札は直積型

[Cards.cs](Cards.cs) では『Domain Modeling Made Functional』のトランプの例にならい、`Suit` の4種類と `Rank` の13種類をそれぞれ `closed record` の選択型にしています。`Card.Standard` はその組み合わせを持つ直積型です。通常札52枚は、この4種類 × 13種類から作ります。

```csharp
var aceOfHearts = new Card.Standard(new Suit.Hearts(), new Rank.Ace());
var joker = new Card.Joker.First();
```

`Card` も選択型です。`Standard` にはスートとランクの両方が必要で、`Joker` にはどちらもありません。`Joker.First` と `Joker.Second` は強さが同じでも別の札です。たとえば、大富豪で一方を出したときに、もう一方は手札に残ります。ケースの比較にはレコードの値等価性を使うため、別々に作った `Rank.Ace` もババ抜きでは同じランクとしてペアになります。

大富豪での強さ、Web のランク表記、スートの色と記号は、それぞれ用途ごとの `switch` で決めます。ケースを追加すると、分岐を足し忘れた箇所がビルドエラーになります。通常札のコンストラクターでは、実行時に渡された `null` も拒否します。[C# の closed リファレンス](https://learn.microsoft.com/dotnet/csharp/language-reference/keywords/closed)

### ゲームに必要な札セットを開始時の型にする

`CardSet` はゲームを始める前の札の構成、`DrawPile` はシャッフル後の山、`CardHand` は引いた札や配られた手札です。セットは `WithoutJokers`、`WithOneJoker`、`WithTwoJokers` の3ケースです。呼び出し側は名前付きのセットを選ぶだけで、札の列挙やジョーカーの追加はセットの生成に閉じています。

```csharp
var oldMaid = OldMaid.Start(CardSet.OldMaid, random, seatCount: 4);
var daifugo = Daifugo.Start(CardSet.Full, random);
```

`OldMaid.Start` が受け取るのは `WithOneJoker`、`Daifugo.Start` が受け取るのは `WithTwoJokers` です。別のゲーム用のセットや、途中まで引いた山を渡すと型が合わず、コンパイル時に分かります。

`Draw(2)` は引いた2枚と残りの山を新しい値として返します。山に1枚しかない場合は `InsufficientCards(1)` が返り、山から札は消費されません。

### 状態と操作を型で分け、次の状態を返す

[OldMaid.cs](OldMaid.cs) の `InProgress` には手札・手番・引く相手があり、`Finished` には負けた席があります。終了後の手番を示すダミー値は不要です。`OldMaid.Play(state, 2)` は元の状態を変更せず、新しい状態と引いた札、ペアの結果を返します。ペアを捨てた結果には実際の2枚が含まれるため、UI はランクから捨て札を推測せず、その2枚を表向きにできます。範囲外の番号や終了後の操作も `TurnResult` のケースとして扱います。

[Daifugo.cs](Daifugo.cs) では、対戦中と順位確定、空の場と札がある場、パスと札を出す操作を、それぞれ別のケースにしています。[DaifugoMeld.cs](DaifugoMeld.cs) は、選んだ札を同ランクの組・階段・ジョーカーだけの組として解釈し、場の枚数・強さ・縛りと照合します。縛りはスートの集合で持ち、出した札のスートがその集合に収まるかを判定します。大富豪の画面と CPU は同じ `LegalPlays` を使い、受け取った操作は `Apply` でも同じ判定を通します。

### Web 側では、入力と表示に専念する

ゲームの進行は C# のドメインで決まり、乱数はシャッフルや CPU の選択に使う箇所へ渡します。[Program.cs](Program.cs) と [DaifugoApi.cs](DaifugoApi.cs) は HTTP の受け口、セッション、手番の番号を管理します。同じ画面から古い手番の操作を再送すると、サーバーは現在の状態を返して再適用を防ぎます。

画面に渡す JSON は Web 用の DTO に変換します。[GameSession.cs](GameSession.cs) の `CardView` は、通常札を `♥A` のような表示用ラベルと色に変換します。ババ抜きではプレイヤー自身の手札・相手の枚数・見せてよい札だけを公開し、JavaScript はその結果で引いた札やペアを動かします。大富豪の縛りスートをビット値に変換するのも HTTP の応答を作る段階です。対戦の状態はローカルサーバーのメモリに保存します。

## 大富豪の採用ルール

[日本大富豪連盟の公式ルールブック](https://daifugojapan.com/rule-book) を参照。通常札52枚とジョーカー2枚のうち、通常札2枚を伏せて4人に13枚ずつ配ります。同じ枚数・構成の強い手で応じ、パスした席は場が流れるまで待ちます。

- 同ランク出し、同一スートの階段、ジョーカーの代用
- 革命・革命返し、8切り、スート縛り、スペ3返し
- 反則上がりと順位、連戦での都落ちとカード交換

初戦はプレイヤーから始めます。次戦は前戦の大貧民が先手です。このサンプルでは交換の選択を自動化し、上位席は弱い札から、下位席は強い札から渡します。
