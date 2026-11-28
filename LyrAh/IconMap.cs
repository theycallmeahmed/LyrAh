using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace LyrAh;

public static class IconMap
{
	private static readonly Dictionary<string, string> Map;

	private static readonly (string Part, string Icon)[] Categories;

	public static string? For(string word)
	{
		string text = Regex.Replace(word.ToLowerInvariant(), "[^a-z\\u0600-\\u06FF]", "");
		if (text.Length == 0)
		{
			return null;
		}
		if (Map.TryGetValue(text, out string value))
		{
			return value;
		}
		foreach (string item in Stems(text))
		{
			if (Map.TryGetValue(item, out value))
			{
				return value;
			}
		}
		(string, string)[] categories = Categories;
		for (int i = 0; i < categories.Length; i++)
		{
			var (text2, result) = categories[i];
			if (text.Length > text2.Length && text.Contains(text2))
			{
				return result;
			}
		}
		return null;
	}

	private static IEnumerable<string> Stems(string key)
	{
		if (key.EndsWith("ies") && key.Length > 4)
		{
			string text = key;
			yield return text.Substring(0, text.Length - 3) + "y";
		}
		if (key.EndsWith("es") && key.Length > 3)
		{
			string text = key;
			yield return text.Substring(0, text.Length - 2);
		}
		if (key.EndsWith("s") && key.Length > 2)
		{
			string text = key;
			yield return text.Substring(0, text.Length - 1);
		}
		if (key.EndsWith("ing") && key.Length > 5)
		{
			string text = key;
			yield return text.Substring(0, text.Length - 3);
			text = key;
			yield return text.Substring(0, text.Length - 3) + "e";
			if (key.Length > 6)
			{
				if (key[key.Length - 4] == key[key.Length - 5])
				{
					text = key;
					yield return text.Substring(0, text.Length - 4);
				}
			}
		}
		if (key.EndsWith("ed") && key.Length > 4)
		{
			string text = key;
			yield return text.Substring(0, text.Length - 2);
			text = key;
			yield return text.Substring(0, text.Length - 1);
		}
		if (key.EndsWith("ly") && key.Length > 4)
		{
			string text = key;
			yield return text.Substring(0, text.Length - 2);
		}
	}

	static IconMap()
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		dictionary["angel"] = "\ud83d\udc7c";
		dictionary["baby"] = "\ud83d\udc76";
		dictionary["black"] = "⚫";
		dictionary["blood"] = "\ud83e\ude78";
		dictionary["blue"] = "\ud83d\udd35";
		dictionary["bone"] = "\ud83e\uddb4";
		dictionary["boy"] = "\ud83d\udc66";
		dictionary["brain"] = "\ud83e\udde0";
		dictionary["broken"] = "\ud83d\udc94";
		dictionary["burn"] = "\ud83d\udd25";
		dictionary["call"] = "\ud83d\udcde";
		dictionary["car"] = "\ud83d\ude97";
		dictionary["cash"] = "\ud83d\udcb5";
		dictionary["city"] = "\ud83c\udfd9\ufe0f";
		dictionary["clock"] = "\ud83d\udd50";
		dictionary["coin"] = "\ud83e\ude99";
		dictionary["cold"] = "❄";
		dictionary["crown"] = "\ud83d\udc51";
		dictionary["cry"] = "\ud83d\ude22";
		dictionary["dance"] = "\ud83d\udc83";
		dictionary["dark"] = "\ud83c\udf11";
		dictionary["dead"] = "\ud83d\udc80";
		dictionary["devil"] = "\ud83d\ude08";
		dictionary["diamond"] = "\ud83d\udc8e";
		dictionary["die"] = "\ud83d\udc80";
		dictionary["door"] = "\ud83d\udeaa";
		dictionary["down"] = "⬇\ufe0f";
		dictionary["dream"] = "\ud83d\udcad";
		dictionary["dreams"] = "\ud83d\udcad";
		dictionary["drink"] = "\ud83e\udd43";
		dictionary["drive"] = "\ud83d\ude97";
		dictionary["dry"] = "\ud83d\udca6";
		dictionary["earth"] = "\ud83c\udf0d";
		dictionary["eye"] = "\ud83d\udc41";
		dictionary["eyes"] = "\ud83d\udc40";
		dictionary["fall"] = "\ud83c\udf42";
		dictionary["fire"] = "\ud83d\udd25";
		dictionary["flame"] = "\ud83d\udd25";
		dictionary["flower"] = "\ud83c\udf38";
		dictionary["fly"] = "\ud83d\udd4a";
		dictionary["forever"] = "♾";
		dictionary["ghost"] = "\ud83d\udc7b";
		dictionary["girl"] = "\ud83d\udc67";
		dictionary["god"] = "\ud83d\ude4f";
		dictionary["gold"] = "⭐";
		dictionary["green"] = "\ud83d\udfe2";
		dictionary["guitar"] = "\ud83c\udfb8";
		dictionary["happy"] = "\ud83d\ude42";
		dictionary["hear"] = "\ud83d\udc42";
		dictionary["heart"] = "❤\ufe0f";
		dictionary["heaven"] = "☁";
		dictionary["hell"] = "\ud83d\udd25";
		dictionary["high"] = "\ud83d\ude80";
		dictionary["hold"] = "✋";
		dictionary["home"] = "\ud83c\udfe0";
		dictionary["hot"] = "\ud83d\udd25";
		dictionary["house"] = "\ud83c\udfe0";
		dictionary["key"] = "\ud83d\udd11";
		dictionary["king"] = "\ud83e\udd34";
		dictionary["kiss"] = "\ud83d\udc8b";
		dictionary["life"] = "\ud83c\udf31";
		dictionary["light"] = "\ud83d\udca1";
		dictionary["lips"] = "\ud83d\udc44";
		dictionary["lock"] = "\ud83d\udd12";
		dictionary["loud"] = "\ud83d\udd0a";
		dictionary["love"] = "❤";
		dictionary["lucky"] = "\ud83d\ude0a";
		dictionary["man"] = "\ud83d\udc68";
		dictionary["mind"] = "\ud83e\udde0";
		dictionary["money"] = "\ud83d\udcb0";
		dictionary["moon"] = "\ud83c\udf19";
		dictionary["morning"] = "\ud83c\udf05";
		dictionary["music"] = "\ud83c\udfb5";
		dictionary["name"] = "✍\ufe0f";
		dictionary["night"] = "\ud83c\udf19";
		dictionary["ocean"] = "\ud83c\udf0a";
		dictionary["old"] = "\ud83d\udc74";
		dictionary["pain"] = "\ud83d\udc94";
		dictionary["paper"] = "\ud83d\udcf0";
		dictionary["phone"] = "\ud83d\udcf1";
		dictionary["piano"] = "\ud83c\udfb9";
		dictionary["plane"] = "✈\ufe0f";
		dictionary["pray"] = "\ud83d\ude4f";
		dictionary["queen"] = "\ud83d\udc78";
		dictionary["rain"] = "\ud83c\udf27\ufe0f";
		dictionary["red"] = "\ud83d\udd34";
		dictionary["road"] = "\ud83d\udee3\ufe0f";
		dictionary["rocket"] = "\ud83d\ude80";
		dictionary["rose"] = "\ud83c\udf39";
		dictionary["run"] = "\ud83c\udfc3";
		dictionary["runs"] = "\ud83c\udfc3";
		dictionary["sad"] = "\ud83d\ude22";
		dictionary["sea"] = "\ud83c\udf0a";
		dictionary["sing"] = "\ud83c\udfa4";
		dictionary["sky"] = "⛅";
		dictionary["slows"] = "\ud83d\udc22";
		dictionary["smile"] = "\ud83d\ude42";
		dictionary["smoke"] = "\ud83d\udeac";
		dictionary["snow"] = "❄";
		dictionary["song"] = "\ud83c\udfb5";
		dictionary["soul"] = "\ud83d\udc7b";
		dictionary["star"] = "⭐";
		dictionary["stars"] = "✨";
		dictionary["storm"] = "⛈";
		dictionary["sun"] = "☀\ufe0f";
		dictionary["tears"] = "\ud83d\udca7";
		dictionary["time"] = "\ud83d\udd50";
		dictionary["walk"] = "\ud83d\udeb6";
		dictionary["war"] = "⚔";
		dictionary["water"] = "\ud83d\udca7";
		dictionary["wave"] = "\ud83c\udf0a";
		dictionary["white"] = "⚪";
		dictionary["wind"] = "\ud83d\udca8";
		dictionary["wine"] = "\ud83c\udf77";
		dictionary["woman"] = "\ud83d\udc69";
		dictionary["world"] = "\ud83c\udf0d";
		dictionary["you"] = "\ud83e\uddcd";
		dictionary["your"] = "\ud83e\uddcd";
		dictionary["alive"] = "❤\ufe0f";
		dictionary["alone"] = "\ud83d\ude36";
		dictionary["arms"] = "\ud83e\udd32";
		dictionary["away"] = "\ud83d\udeb6";
		dictionary["bad"] = "\ud83d\ude21";
		dictionary["beautiful"] = "\ud83c\udf39";
		dictionary["believe"] = "\ud83d\ude4f";
		dictionary["body"] = "\ud83e\uddcd";
		dictionary["book"] = "\ud83d\udcd6";
		dictionary["boyfriend"] = "\ud83d\udc68";
		dictionary["breath"] = "\ud83c\udf2c\ufe0f";
		dictionary["bright"] = "☀\ufe0f";
		dictionary["bullet"] = "\ud83d\udd2b";
		dictionary["butterfly"] = "\ud83e\udd8b";
		dictionary["chain"] = "⛓\ufe0f";
		dictionary["chance"] = "\ud83c\udfb2";
		dictionary["change"] = "\ud83d\udd04";
		dictionary["child"] = "\ud83d\udc67";
		dictionary["chocolate"] = "\ud83c\udf6b";
		dictionary["circle"] = "⭕";
		dictionary["closer"] = "\ud83e\udd17";
		dictionary["cloud"] = "☁\ufe0f";
		dictionary["coffee"] = "☕";
		dictionary["crazy"] = "\ud83e\udd2a";
		dictionary["cry"] = "\ud83d\ude22";
		dictionary["daddy"] = "\ud83d\udc68";
		dictionary["danger"] = "⚠\ufe0f";
		dictionary["darkness"] = "\ud83c\udf11";
		dictionary["daylight"] = "\ud83c\udf1e";
		dictionary["dead"] = "\ud83d\udc80";
		dictionary["death"] = "☠\ufe0f";
		dictionary["deep"] = "\ud83c\udf0a";
		dictionary["desire"] = "\ud83d\udd25";
		dictionary["diamond"] = "\ud83d\udc8e";
		dictionary["die"] = "\ud83d\udc80";
		dictionary["door"] = "\ud83d\udeaa";
		dictionary["down"] = "⬇\ufe0f";
		dictionary["dreamer"] = "\ud83d\udcad";
		dictionary["drink"] = "\ud83c\udf78";
		dictionary["drive"] = "\ud83d\ude97";
		dictionary["drop"] = "\ud83d\udca7";
		dictionary["drug"] = "\ud83d\udc8a";
		dictionary["earth"] = "\ud83c\udf0d";
		dictionary["easy"] = "\ud83d\ude0c";
		dictionary["electric"] = "⚡";
		dictionary["enemy"] = "\ud83d\ude08";
		dictionary["energy"] = "⚡";
		dictionary["everyday"] = "\ud83d\udcc5";
		dictionary["evil"] = "\ud83d\ude08";
		dictionary["eye"] = "\ud83d\udc41\ufe0f";
		dictionary["face"] = "\ud83d\ude0a";
		dictionary["fade"] = "\ud83c\udf2b\ufe0f";
		dictionary["faith"] = "\ud83d\ude4f";
		dictionary["fall"] = "\ud83c\udf42";
		dictionary["famous"] = "⭐";
		dictionary["fast"] = "\ud83d\udca8";
		dictionary["fear"] = "\ud83d\ude31";
		dictionary["feel"] = "\ud83d\udc93";
		dictionary["feeling"] = "\ud83d\udc93";
		dictionary["fight"] = "\ud83e\udd4a";
		dictionary["finger"] = "☝\ufe0f";
		dictionary["firework"] = "\ud83c\udf86";
		dictionary["flower"] = "\ud83c\udf3a";
		dictionary["fly"] = "\ud83e\udd8b";
		dictionary["forever"] = "♾\ufe0f";
		dictionary["forget"] = "\ud83d\udcad";
		dictionary["forgive"] = "\ud83d\ude4f";
		dictionary["free"] = "\ud83d\udd4a\ufe0f";
		dictionary["friend"] = "\ud83e\udd1d";
		dictionary["future"] = "\ud83d\udd2e";
		dictionary["game"] = "\ud83c\udfae";
		dictionary["ghost"] = "\ud83d\udc7b";
		dictionary["girlfriend"] = "\ud83d\udc69";
		dictionary["glass"] = "\ud83e\udd42";
		dictionary["glory"] = "\ud83c\udfc6";
		dictionary["god"] = "\ud83d\ude4f";
		dictionary["gold"] = "\ud83e\ude99";
		dictionary["goodbye"] = "\ud83d\udc4b";
		dictionary["gravity"] = "\ud83c\udf0d";
		dictionary["gun"] = "\ud83d\udd2b";
		dictionary["hair"] = "\ud83d\udc87";
		dictionary["hand"] = "✋";
		dictionary["happy"] = "\ud83d\ude0a";
		dictionary["hate"] = "\ud83d\ude21";
		dictionary["heartbreak"] = "\ud83d\udc94";
		dictionary["heaven"] = "☁\ufe0f";
		dictionary["hell"] = "\ud83d\udd25";
		dictionary["hero"] = "\ud83e\uddb8";
		dictionary["high"] = "\ud83c\udf88";
		dictionary["history"] = "\ud83d\udcdc";
		dictionary["hold"] = "\ud83e\udd32";
		dictionary["hole"] = "\ud83d\udd73\ufe0f";
		dictionary["holy"] = "\ud83d\ude4f";
		dictionary["home"] = "\ud83c\udfe0";
		dictionary["honey"] = "\ud83c\udf6f";
		dictionary["hope"] = "\ud83c\udf1f";
		dictionary["hot"] = "\ud83e\udd75";
		dictionary["hour"] = "\ud83d\udd50";
		dictionary["house"] = "\ud83c\udfe0";
		dictionary["ice"] = "\ud83e\uddca";
		dictionary["imagine"] = "\ud83d\udcad";
		dictionary["insane"] = "\ud83e\udd2a";
		dictionary["jealous"] = "\ud83d\ude24";
		dictionary["jewel"] = "\ud83d\udc8e";
		dictionary["journey"] = "\ud83e\udd7e";
		dictionary["joy"] = "\ud83d\ude04";
		dictionary["jump"] = "\ud83e\udd98";
		dictionary["karma"] = "☯\ufe0f";
		dictionary["key"] = "\ud83d\udd11";
		dictionary["kid"] = "\ud83d\udc66";
		dictionary["killer"] = "\ud83d\udd2a";
		dictionary["kingdom"] = "\ud83d\udc51";
		dictionary["knife"] = "\ud83d\udd2a";
		dictionary["knock"] = "\ud83d\udeaa";
		dictionary["lady"] = "\ud83d\udc69";
		dictionary["lamp"] = "\ud83e\ude94";
		dictionary["laugh"] = "\ud83d\ude02";
		dictionary["legend"] = "\ud83c\udfc6";
		dictionary["letter"] = "✉\ufe0f";
		dictionary["liar"] = "\ud83e\udd25";
		dictionary["lie"] = "\ud83e\udd25";
		dictionary["life"] = "\ud83c\udf31";
		dictionary["lightning"] = "⚡";
		dictionary["lion"] = "\ud83e\udd81";
		dictionary["lip"] = "\ud83d\udc44";
		dictionary["lock"] = "\ud83d\udd12";
		dictionary["lonely"] = "\ud83d\ude36";
		dictionary["long"] = "\ud83d\udccf";
		dictionary["lose"] = "\ud83d\ude22";
		dictionary["lost"] = "\ud83d\udc94";
		dictionary["loud"] = "\ud83d\udd0a";
		dictionary["lover"] = "\ud83d\udc95";
		dictionary["loyal"] = "\ud83d\udc15";
		dictionary["luck"] = "\ud83c\udf40";
		dictionary["mad"] = "\ud83d\ude21";
		dictionary["magic"] = "✨";
		dictionary["man"] = "\ud83d\udc68";
		dictionary["mask"] = "\ud83c\udfad";
		dictionary["memory"] = "\ud83d\udcad";
		dictionary["middle"] = "\ud83c\udfaf";
		dictionary["million"] = "\ud83d\udcb0";
		dictionary["mind"] = "\ud83e\udde0";
		dictionary["mirror"] = "\ud83e\ude9e";
		dictionary["miss"] = "\ud83d\udc94";
		dictionary["mistake"] = "❌";
		dictionary["momma"] = "\ud83d\udc69";
		dictionary["money"] = "\ud83d\udcb5";
		dictionary["monster"] = "\ud83d\udc79";
		dictionary["morning"] = "\ud83c\udf05";
		dictionary["mother"] = "\ud83d\udc69";
		dictionary["mountain"] = "⛰\ufe0f";
		dictionary["mouth"] = "\ud83d\udc44";
		dictionary["move"] = "\ud83d\udca8";
		dictionary["movie"] = "\ud83c\udfac";
		dictionary["music"] = "\ud83c\udfb5";
		dictionary["name"] = "\ud83d\udcdd";
		dictionary["neck"] = "\ud83d\udcff";
		dictionary["never"] = "\ud83d\udeab";
		dictionary["new"] = "✨";
		dictionary["nightmare"] = "\ud83d\ude31";
		dictionary["nobody"] = "\ud83d\ude36";
		dictionary["noise"] = "\ud83d\udd0a";
		dictionary["nose"] = "\ud83d\udc43";
		dictionary["number"] = "\ud83d\udd22";
		dictionary["ocean"] = "\ud83c\udf0a";
		dictionary["old"] = "\ud83d\udc74";
		dictionary["omen"] = "\ud83d\udd2e";
		dictionary["one"] = "1\ufe0f\u20e3";
		dictionary["open"] = "\ud83d\udd13";
		dictionary["pain"] = "\ud83d\ude16";
		dictionary["paint"] = "\ud83c\udfa8";
		dictionary["paper"] = "\ud83d\udcc4";
		dictionary["paradise"] = "\ud83c\udf34";
		dictionary["party"] = "\ud83c\udf89";
		dictionary["past"] = "\ud83d\udd59";
		dictionary["peace"] = "☮\ufe0f";
		dictionary["people"] = "\ud83d\udc65";
		dictionary["perfect"] = "✨";
		dictionary["phone"] = "\ud83d\udcf1";
		dictionary["photo"] = "\ud83d\udcf8";
		dictionary["picture"] = "\ud83d\uddbc\ufe0f";
		dictionary["pink"] = "\ud83c\udf38";
		dictionary["place"] = "\ud83d\udccd";
		dictionary["plane"] = "✈\ufe0f";
		dictionary["planet"] = "\ud83e\ude90";
		dictionary["play"] = "▶\ufe0f";
		dictionary["poison"] = "☠\ufe0f";
		dictionary["police"] = "\ud83d\ude94";
		dictionary["power"] = "⚡";
		dictionary["pray"] = "\ud83d\ude4f";
		dictionary["pretty"] = "\ud83c\udf38";
		dictionary["price"] = "\ud83c\udff7\ufe0f";
		dictionary["pride"] = "\ud83e\udd81";
		dictionary["prince"] = "\ud83e\udd34";
		dictionary["princess"] = "\ud83d\udc78";
		dictionary["promise"] = "\ud83e\udd1d";
		dictionary["purple"] = "\ud83d\udfe3";
		dictionary["queen"] = "\ud83d\udc51";
		dictionary["question"] = "❓";
		dictionary["quiet"] = "\ud83e\udd2b";
		dictionary["race"] = "\ud83c\udfce\ufe0f";
		dictionary["radio"] = "\ud83d\udcfb";
		dictionary["rage"] = "\ud83d\ude21";
		dictionary["rainbow"] = "\ud83c\udf08";
		dictionary["rap"] = "\ud83c\udfa4";
		dictionary["real"] = "\ud83d\udcaf";
		dictionary["rebel"] = "\ud83d\ude0e";
		dictionary["red"] = "\ud83d\udd34";
		dictionary["regret"] = "\ud83d\ude1e";
		dictionary["remember"] = "\ud83d\udcad";
		dictionary["rich"] = "\ud83d\udcb0";
		dictionary["ride"] = "\ud83d\ude97";
		dictionary["ring"] = "\ud83d\udc8d";
		dictionary["riot"] = "\ud83d\udd25";
		dictionary["rise"] = "\ud83c\udf05";
		dictionary["river"] = "\ud83c\udf0a";
		dictionary["road"] = "\ud83d\udee3\ufe0f";
		dictionary["rock"] = "\ud83e\udea8";
		dictionary["rocket"] = "\ud83d\ude80";
		dictionary["roll"] = "\ud83c\udfb2";
		dictionary["roof"] = "\ud83c\udfe0";
		dictionary["room"] = "\ud83d\udeaa";
		dictionary["rose"] = "\ud83c\udf39";
		dictionary["royal"] = "\ud83d\udc51";
		dictionary["run"] = "\ud83c\udfc3";
		dictionary["sad"] = "\ud83d\ude22";
		dictionary["safe"] = "\ud83d\udee1\ufe0f";
		dictionary["sail"] = "⛵";
		dictionary["sand"] = "\ud83c\udfd6\ufe0f";
		dictionary["savage"] = "\ud83d\ude08";
		dictionary["save"] = "\ud83d\udee1\ufe0f";
		dictionary["scar"] = "\ud83e\ude79";
		dictionary["scream"] = "\ud83d\ude31";
		dictionary["sea"] = "\ud83c\udf0a";
		dictionary["secret"] = "\ud83e\udd2b";
		dictionary["seed"] = "\ud83c\udf31";
		dictionary["shadow"] = "\ud83d\udc64";
		dictionary["shake"] = "\ud83e\udd1d";
		dictionary["shame"] = "\ud83d\ude1e";
		dictionary["shine"] = "✨";
		dictionary["ship"] = "\ud83d\udea2";
		dictionary["shoe"] = "\ud83d\udc5f";
		dictionary["shot"] = "\ud83d\udd2b";
		dictionary["show"] = "\ud83c\udfac";
		dictionary["sick"] = "\ud83e\udd12";
		dictionary["sign"] = "\ud83e\udea7";
		dictionary["silence"] = "\ud83e\udd2b";
		dictionary["silver"] = "\ud83e\udd48";
		dictionary["sin"] = "\ud83d\ude08";
		dictionary["sing"] = "\ud83c\udfa4";
		dictionary["singer"] = "\ud83c\udfa4";
		dictionary["single"] = "\ud83d\ude36";
		dictionary["sister"] = "\ud83d\udc69";
		dictionary["skin"] = "✋";
		dictionary["skyline"] = "\ud83c\udf06";
		dictionary["sleep"] = "\ud83d\ude34";
		dictionary["slow"] = "\ud83d\udc22";
		dictionary["smile"] = "\ud83d\ude0a";
		dictionary["smoke"] = "\ud83d\udca8";
		dictionary["snake"] = "\ud83d\udc0d";
		dictionary["snow"] = "❄\ufe0f";
		dictionary["soldier"] = "\ud83e\ude96";
		dictionary["song"] = "\ud83c\udfb5";
		dictionary["sorry"] = "\ud83d\ude1e";
		dictionary["soulmate"] = "\ud83d\udc95";
		dictionary["sound"] = "\ud83d\udd0a";
		dictionary["space"] = "\ud83c\udf0c";
		dictionary["spark"] = "✨";
		dictionary["speed"] = "\ud83d\udca8";
		dictionary["spell"] = "✨";
		dictionary["spider"] = "\ud83d\udd77\ufe0f";
		dictionary["spirit"] = "\ud83d\udc7b";
		dictionary["stage"] = "\ud83c\udfad";
		dictionary["starlight"] = "\ud83c\udf1f";
		dictionary["stay"] = "\ud83d\udecb\ufe0f";
		dictionary["stone"] = "\ud83e\udea8";
		dictionary["storm"] = "⛈\ufe0f";
		dictionary["story"] = "\ud83d\udcd6";
		dictionary["street"] = "\ud83d\udee3\ufe0f";
		dictionary["strong"] = "\ud83d\udcaa";
		dictionary["studio"] = "\ud83c\udf99\ufe0f";
		dictionary["summer"] = "\ud83c\udf1e";
		dictionary["sunset"] = "\ud83c\udf07";
		dictionary["sunshine"] = "\ud83c\udf1e";
		dictionary["superstar"] = "\ud83c\udf1f";
		dictionary["sweet"] = "\ud83c\udf6c";
		dictionary["swim"] = "\ud83c\udfca";
		dictionary["sword"] = "⚔\ufe0f";
		dictionary["table"] = "\ud83c\udf7d\ufe0f";
		dictionary["tail"] = "\ud83d\udc15";
		dictionary["talk"] = "\ud83d\udde3\ufe0f";
		dictionary["tall"] = "\ud83e\udd92";
		dictionary["taste"] = "\ud83d\udc45";
		dictionary["tattoo"] = "\ud83e\ude89";
		dictionary["taxi"] = "\ud83d\ude95";
		dictionary["tear"] = "\ud83d\udca7";
		dictionary["tears"] = "\ud83d\ude22";
		dictionary["telephone"] = "☎\ufe0f";
		dictionary["tell"] = "\ud83d\udde3\ufe0f";
		dictionary["temple"] = "\ud83d\uded5";
		dictionary["temptation"] = "\ud83c\udf4e";
		dictionary["throne"] = "\ud83d\udc51";
		dictionary["thunder"] = "⚡";
		dictionary["ticket"] = "\ud83c\udfab";
		dictionary["tiger"] = "\ud83d\udc2f";
		dictionary["tight"] = "\ud83e\udd32";
		dictionary["time"] = "\ud83d\udd50";
		dictionary["tired"] = "\ud83d\ude34";
		dictionary["tongue"] = "\ud83d\udc45";
		dictionary["tonight"] = "\ud83c\udf03";
		dictionary["tooth"] = "\ud83e\uddb7";
		dictionary["top"] = "\ud83d\udd1d";
		dictionary["touch"] = "✋";
		dictionary["tough"] = "\ud83d\udcaa";
		dictionary["tower"] = "\ud83d\uddfc";
		dictionary["town"] = "\ud83c\udfd8\ufe0f";
		dictionary["toy"] = "\ud83e\udd78";
		dictionary["train"] = "\ud83d\ude82";
		dictionary["trap"] = "\ud83e\udea4";
		dictionary["travel"] = "\ud83e\uddf3";
		dictionary["treasure"] = "\ud83d\udc8e";
		dictionary["tree"] = "\ud83c\udf33";
		dictionary["trick"] = "\ud83c\udfad";
		dictionary["trip"] = "\ud83e\uddf3";
		dictionary["trophy"] = "\ud83c\udfc6";
		dictionary["trouble"] = "⚠\ufe0f";
		dictionary["truck"] = "\ud83d\ude9a";
		dictionary["true"] = "\ud83d\udcaf";
		dictionary["trust"] = "\ud83e\udd1d";
		dictionary["truth"] = "\ud83d\udcaf";
		dictionary["try"] = "\ud83d\udcaa";
		dictionary["tune"] = "\ud83c\udfb5";
		dictionary["turn"] = "\ud83d\udd04";
		dictionary["two"] = "2\ufe0f\u20e3";
		dictionary["ugly"] = "\ud83d\ude23";
		dictionary["umbrella"] = "☂\ufe0f";
		dictionary["under"] = "⬇\ufe0f";
		dictionary["universe"] = "\ud83c\udf0c";
		dictionary["up"] = "⬆\ufe0f";
		dictionary["vampire"] = "\ud83e\udddb";
		dictionary["victory"] = "\ud83c\udfc6";
		dictionary["video"] = "\ud83d\udcf9";
		dictionary["villain"] = "\ud83d\ude08";
		dictionary["violin"] = "\ud83c\udfbb";
		dictionary["voice"] = "\ud83c\udfa4";
		dictionary["wait"] = "⌛";
		dictionary["wake"] = "⏰";
		dictionary["walk"] = "\ud83d\udeb6";
		dictionary["wall"] = "\ud83e\uddf1";
		dictionary["wander"] = "\ud83e\udd7e";
		dictionary["want"] = "\ud83d\udd25";
		dictionary["war"] = "⚔\ufe0f";
		dictionary["warm"] = "\ud83e\udd17";
		dictionary["warrior"] = "⚔\ufe0f";
		dictionary["wash"] = "\ud83d\udebf";
		dictionary["waste"] = "\ud83d\uddd1\ufe0f";
		dictionary["watch"] = "⌚";
		dictionary["water"] = "\ud83d\udca7";
		dictionary["wave"] = "\ud83c\udf0a";
		dictionary["weak"] = "\ud83d\ude1e";
		dictionary["weapon"] = "⚔\ufe0f";
		dictionary["weather"] = "\ud83c\udf24\ufe0f";
		dictionary["wedding"] = "\ud83d\udc92";
		dictionary["weekend"] = "\ud83c\udf89";
		dictionary["weird"] = "\ud83d\ude1c";
		dictionary["west"] = "\ud83c\udf07";
		dictionary["wet"] = "\ud83d\udca6";
		dictionary["wheel"] = "\ud83c\udfa1";
		dictionary["whip"] = "\ud83d\ude97";
		dictionary["whiskey"] = "\ud83e\udd43";
		dictionary["white"] = "⚪";
		dictionary["wicked"] = "\ud83d\ude08";
		dictionary["wide"] = "\ud83c\udf0d";
		dictionary["wife"] = "\ud83d\udc69";
		dictionary["wild"] = "\ud83d\udc06";
		dictionary["win"] = "\ud83c\udfc6";
		dictionary["wind"] = "\ud83c\udf2c\ufe0f";
		dictionary["window"] = "\ud83e\ude9f";
		dictionary["wine"] = "\ud83c\udf77";
		dictionary["wing"] = "\ud83e\udebd";
		dictionary["winner"] = "\ud83c\udfc6";
		dictionary["winter"] = "☃\ufe0f";
		dictionary["wire"] = "\ud83d\udd0c";
		dictionary["wish"] = "\ud83c\udf20";
		dictionary["witch"] = "\ud83e\uddd9";
		dictionary["wolf"] = "\ud83d\udc3a";
		dictionary["woman"] = "\ud83d\udc69";
		dictionary["wonder"] = "\ud83d\udcad";
		dictionary["wood"] = "\ud83e\udeb5";
		dictionary["word"] = "\ud83d\udcdd";
		dictionary["work"] = "\ud83d\udcbc";
		dictionary["worldwide"] = "\ud83c\udf0d";
		dictionary["worry"] = "\ud83d\ude1f";
		dictionary["worth"] = "\ud83d\udc8e";
		dictionary["wrist"] = "⌚";
		dictionary["wrong"] = "❌";
		dictionary["young"] = "\ud83d\udc76";
		dictionary["zero"] = "0\ufe0f\u20e3";
		dictionary["zone"] = "\ud83c\udfaf";
		Map = dictionary;
		Categories = new(string, string)[24]
		{
			("heart", "❤\ufe0f"),
			("star", "⭐"),
			("moon", "\ud83c\udf19"),
			("night", "\ud83c\udf03"),
			("fire", "\ud83d\udd25"),
			("rain", "\ud83c\udf27\ufe0f"),
			("dream", "\ud83d\udcad"),
			("dance", "\ud83d\udc83"),
			("love", "❤\ufe0f"),
			("angel", "\ud83d\udc7c"),
			("devil", "\ud83d\ude08"),
			("ghost", "\ud83d\udc7b"),
			("king", "\ud83d\udc51"),
			("queen", "\ud83d\udc51"),
			("kiss", "\ud83d\udc8b"),
			("rose", "\ud83c\udf39"),
			("gold", "\ud83e\ude99"),
			("blood", "\ud83e\ude78"),
			("storm", "⛈\ufe0f"),
			("ocean", "\ud83c\udf0a"),
			("baby", "\ud83d\udc76"),
			("girl", "\ud83d\udc67"),
			("boy", "\ud83d\udc66"),
			("sun", "☀\ufe0f")
		};
	}
}
