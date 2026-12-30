using MarketData.Core.Normalization;
using Xunit;

namespace MarketData.Core.Tests;

public class SymbolMapperTests
{
    [Theory]
    [InlineData("BTC-USD", "BTCUSDT")]  // Binance quotes in USDT
    [InlineData("ETH-USD", "ETHUSDT")]
    [InlineData("ETH-BTC", "ETHBTC")]
    public void Binance_mapping(string canonical, string expected)
        => Assert.Equal(expected, SymbolMapper.ToBinance(canonical));

    [Theory]
    [InlineData("BTC-USD", "XBTUSD")]   // Kraken calls BTC "XBT"
    [InlineData("ETH-USD", "ETHUSD")]
    public void Kraken_mapping(string canonical, string expected)
        => Assert.Equal(expected, SymbolMapper.ToKraken(canonical));

    [Fact]
    public void Coinbase_keeps_base_quote() => Assert.Equal("BTC-USD", SymbolMapper.ToCoinbase("btc-usd"));

    [Theory]
    [InlineData("BTCUSD")]
    [InlineData("")]
    [InlineData("BTC-")]
    public void Invalid_symbols_throw(string bad)
        => Assert.Throws<ArgumentException>(() => SymbolMapper.Split(bad));
}
